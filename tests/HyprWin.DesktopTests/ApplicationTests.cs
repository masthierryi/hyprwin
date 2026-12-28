using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using HyprWin.Core;
using HyprWin.Ipc;
using HyprWin.Win32;
using Microsoft.Win32.SafeHandles;
using static HyprWin.Win32.Native;

namespace HyprWin.DesktopTests;

internal static partial class Program
{
    [LibraryImport("kernel32.dll")]
    private static partial int GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);

    private static async Task<JsonElement> Request(Process manager, string command)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var pipe = new NamedPipeClientStream(".", IpcServer.PipeName, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(timeout.Token);
        // The real pipe name is per user, not per desktop. Never send to another instance.
        if (manager.HasExited || GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid) == 0 || pid != manager.Id)
            throw new InvalidOperationException("Pipe does not belong to the fixture");
        await pipe.WriteAsync(Encoding.UTF8.GetBytes(command + "\n"), timeout.Token);
        using var reader = new StreamReader(pipe);
        string? line = await reader.ReadLineAsync(timeout.Token);
        if (line is null && command == "quit") return default; // shutdown may close the pipe before the reply
        var result = JsonSerializer.Deserialize<JsonElement>(line ?? throw new EndOfStreamException(command));
        if (result.ValueKind == JsonValueKind.Object && result.TryGetProperty("error", out var error))
            throw new InvalidOperationException($"{command} failed: {error}");
        return result;
    }

    private static void TestApplication(string desktop, bool animations, int seconds)
    {
        if (Mutex.TryOpenExisting(@"Local\HyprWin", out var existing))
        {
            existing.Dispose();
            throw new InvalidOperationException("HyprWin is already running");
        }
        string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), desktop)).FullName;
        string config = Path.Combine(folder, "init.lua");
        string log = Path.Combine(folder, "hyprwin.log");
        Console.WriteLine($"Private application logs: {folder}");
        File.WriteAllText(config, $$"""
            config = { animations = {{(animations ? "true" : "false")}}, tray_icon = false,
                       focus_follows_mouse = false, split_direction = "right" }
            windowrule('ignore', { title = '' })
            windowrule('tile', { class = 'HyprWinFixture' })
            """);
        nint a = Open("A", 50), b = Open("B", 100);
        var original = (Window.OuterRect(a), Window.OuterRect(b));
        bool Restored() => Window.IsShown(a) && Window.IsShown(b) && (Window.OuterRect(a), Window.OuterRect(b)) == original
            && ((GetWindowLong(a, GWL_EXSTYLE) | GetWindowLong(b, GWL_EXSTYLE)) & WS_EX_LAYERED) == 0;
        bool Tiled() => Window.IsShown(a) && Window.IsShown(b)
            && (Window.Frame(a).Right < Window.Frame(b).X || Window.Frame(b).Right < Window.Frame(a).X);

        string host = Environment.GetEnvironmentVariable("HYPRWIN_TEST_HOST") ?? throw new Exception("Use tools/local-test.ps1");
        var start = new ProcessStartInfo(host, ["--config", config]) { CreateNoWindow = true, UseShellExecute = false };
        start.Environment["HYPRWIN_TEST_DESKTOP"] = desktop;
        if (seconds == 0)
        {
            start.ArgumentList.Add("--list");
            start.RedirectStandardOutput = true;
            using var list = Process.Start(start) ?? throw new Exception("Cannot list test windows");
            string output = list.StandardOutput.ReadToEnd();
            Check("list finds both test windows without moving them", () => list.HasExited && list.ExitCode == 0 && Restored()
                && output.Contains("class=HyprWinFixture  \"A\"") && output.Contains("class=HyprWinFixture  \"B\""));
            start.ArgumentList.Remove("--list");
            start.RedirectStandardOutput = false;
        }
        using var manager = Process.Start(start) ?? throw new Exception("Cannot launch test manager");
        JsonElement Ask(string command) => Request(manager, command).GetAwaiter().GetResult();
        Check("IPC running", () => Ask("status").GetProperty("running").GetBoolean());
        var windows = Ask("windows").EnumerateArray().ToDictionary(w => (nint)w.GetProperty("hwnd").GetInt64());
        Rect Target(nint id)
        {
            int Value(string key) => windows[id].GetProperty(key).GetInt32();
            return new(Value("x"), Value("y"), Value("width"), Value("height"));
        }
        string home = windows[a].GetProperty("workspace").GetString()!;
        Check("only fixture handles managed", () => windows.Count == 2 && windows[b].GetProperty("workspace").GetString() == home);
        var pair = (Target(a), Target(b));
        Check("tiled before IPC", () => Tiled() && (Window.Frame(a), Window.Frame(b)) == pair);
        if (seconds > 0)
        {
            Soak(a, b, seconds, command => Ask(command));
        }
        else
        {
            Ask($"dispatchwindow {a} swapsplit");
            Check("IPC swaps real frames", () => (Window.Frame(a), Window.Frame(b)) == (pair.Item2, pair.Item1));
            Ask($"dispatchwindow {a} resize right");
            Check("IPC resizes both tiles", () => Tiled() && Window.Frame(a) != pair.Item2 && Window.Frame(b) != pair.Item1);
            Ask($"dispatchwindow {a} movetoworkspacesilent 99");
            Check("silent transfer hides only A", () => !IsWindowVisible(a) && Window.IsShown(b));
            for (int i = 0; i < 6; i++)
            {
                Ask("dispatch workspace 99");
                Ask($"dispatch workspace {home}");
            }
            ShowWindowAsync(a, SW_SHOWNA);
            Thread.Sleep(700);
            Check("late unactivated show never reverses rapid transfer", () => !IsWindowVisible(a) && Window.IsShown(b)
                && Ask("windows").EnumerateArray().Single(w => w.GetProperty("visible").GetBoolean()).GetProperty("hwnd").GetInt64() == b);
            Ask("dispatch workspace 99");
            Check("only A shows on 99", () => Window.IsShown(a) && !IsWindowVisible(b));
            Ask("pause");
            Check("pause restores both", Restored);
            Ask("resume");
            Check("resume preserves ownership", () => Window.IsShown(a) && !IsWindowVisible(b));
            Ask($"dispatchwindow {a} movetoworkspace {home}");
            Check("return to original workspace", Tiled);
        }
        Ask("quit");
        Check("clean exit", () => manager.HasExited && manager.ExitCode == 0);
        Check("quit restores both", Restored);
        if (seconds == 0)
        {
            // A momentarily absent mutex does not mean the recovery child has finished.
            string marker = $"{log}.{manager.Id}.watchdog";
            Check("first recovery child exited before relaunch", () =>
            {
                if (!File.Exists(marker) || !int.TryParse(File.ReadAllText(marker), out int pid)) return false;
                try { using var child = Process.GetProcessById(pid); return child.HasExited; }
                catch (ArgumentException) { return true; }
            });
            using var crash = Process.Start(start) ?? throw new Exception("Cannot start crash manager");
            Request(crash, "status").GetAwaiter().GetResult();
            Check("ready for watchdog recovery", Tiled);
            Request(crash, "dispatch workspace 98").GetAwaiter().GetResult();
            Check("hidden before killing manager", () => !IsWindowVisible(a) && !IsWindowVisible(b));
            crash.Kill();
            Check("real recovery child restores both clients", Restored);
        }
        Check("no application errors", () => File.Exists(log) && !File.ReadLines(log).Any(line => line.Contains(" ERROR ")));
    }

    // One writer on the sample window's message thread. Ignore Z-order updates and
    // measure adjacent *changed* positions inside each animation, excluding idle gaps.
    private static nint _sampleWindow;
    private static readonly long[] Times = new long[1024];
    private static int _count;
    private static Rect _last;

    private static void RecordPosition(nint hwnd)
    {
        var frame = Window.OuterRect(hwnd);
        if (_last == frame) return;
        _last = frame;
        Times[_count % Times.Length] = Stopwatch.GetTimestamp();
        Volatile.Write(ref _count, _count + 1);
    }

    private static void Soak(nint a, nint b, int seconds, Action<string> send)
    {
        var clock = Stopwatch.StartNew();
        int swaps = 0;
        List<double> intervals = [];
        Volatile.Write(ref _sampleWindow, a);
        do
        {
            var target = (Window.Frame(b), Window.Frame(a));
            int first = Volatile.Read(ref _count);
            send($"dispatchwindow {a} swapsplit");
            Thread.Sleep(300); // default motion lasts 250 ms
            if ((Window.Frame(a), Window.Frame(b)) != target)
                Check($"swap {swaps + 1} lands", () => (Window.Frame(a), Window.Frame(b)) == target);
            int count = Volatile.Read(ref _count);
            if (count - first > Times.Length) throw new Exception("Sample buffer overflow");
            for (int i = first + 1; i < count; i++)
                intervals.Add(Stopwatch.GetElapsedTime(Times[(i - 1) % Times.Length], Times[i % Times.Length]).TotalMilliseconds);
            swaps++;
        } while (clock.Elapsed.TotalSeconds < seconds);
        Volatile.Write(ref _sampleWindow, 0);
        if (intervals.Count == 0) throw new Exception("No animation intervals measured");
        intervals.Sort();
        double P(double q) => intervals[(int)Math.Ceiling(q * intervals.Count) - 1];
        Console.WriteLine(FormattableString.Invariant($"Motion: {swaps} IPC swaps in {clock.Elapsed.TotalSeconds:F1} s, {intervals.Count} intervals, p50 {P(.50):F2} ms, p95 {P(.95):F2} ms, p99 {P(.99):F2} ms, max {P(1):F2} ms"));
    }
}
