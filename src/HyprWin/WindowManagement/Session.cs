using System.Diagnostics;
using System.Text.Json;
using HyprWin.Core;
using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

/// <summary>
/// Which window is on which workspace, on disk. It is written before any window is hidden, so that windows can
/// always be found again after a crash. It also keeps windows on their workspace over a pause or restart.
/// </summary>
internal sealed record Session(IReadOnlyList<string> Visible, IReadOnlyList<Session.Entry> Windows)
{
    public sealed record Entry(long Hwnd, uint Pid, string Workspace, bool Floating, bool Hidden, bool Layered);

    private static readonly string FilePath = Path.Combine(Path.GetDirectoryName(Log.FilePath)!, "session.json");

    public static Session Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Session>(File.ReadAllText(FilePath)) is { Visible: not null, Windows: not null } session)
                return session with { Visible = session.Visible.Where(n => Workspace.IsName(n) && n != Workspace.SpecialName).ToList() };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warn($"Cannot read {FilePath}: {e.Message}");
        }
        return new([], []);
    }

    public void Save()
    {
        try
        {
            // Never leaves a half-written file behind.
            File.WriteAllText(FilePath + ".new", JsonSerializer.Serialize(this));
            File.Move(FilePath + ".new", FilePath, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Cannot write {FilePath}, windows on other workspaces would stay hidden after a crash", e);
        }
    }

    /// <summary>Shows the windows that a HyprWin that did not exit normally left hidden or translucent.</summary>
    public static int Recover()
    {
        int count = 0;
        foreach (var w in Load().Windows)
        {
            nint hwnd = (nint)w.Hwnd;
            if (GetWindowThreadProcessId(hwnd, out uint pid) == 0 || pid != w.Pid) continue;
            if (w.Layered && (GetWindowLong(hwnd, GWL_EXSTYLE) & WS_EX_LAYERED) != 0) Win32.Layered.Remove(hwnd);
            if (!w.Hidden || IsWindowVisible(hwnd)) continue;
            ShowWindowAsync(hwnd, SW_SHOWNA);
            count++;
        }
        return count;
    }

    /// <summary>Starts a second process that calls <see cref="Recover"/> as soon as this one is gone, for whatever reason.</summary>
    public static void StartWatchdog()
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["--watchdog", Environment.ProcessId.ToString()]) { CreateNoWindow = true });
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            Log.Warn($"No watchdog: {e.Message}. After a crash, start HyprWin again to get hidden windows back");
        }
    }

    public static int RunWatchdog(int pid)
    {
        try
        {
            using var main = Process.GetProcessById(pid);
            main.WaitForExit();
        }
        catch (ArgumentException) { } // it is gone already
        // If HyprWin was started again in the meantime, it has taken care of them.
        if (Mutex.TryOpenExisting(Program.MutexName, out var other)) other.Dispose();
        else Recover();
        return 0;
    }
}
