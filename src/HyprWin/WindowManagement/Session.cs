using System.Diagnostics;
using System.Text.Json;
using HyprWin.Core;
using HyprWin.Core.Layouts;
using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

/// <summary>
/// Which window is on which workspace, on disk. It is written before any window is hidden, so that windows can
/// always be found again after a crash. It also keeps windows on their workspace over a pause or restart.
/// </summary>
internal sealed record Session(IReadOnlyList<string> Visible, IReadOnlyList<Session.Entry> Windows)
{
    public sealed record SavedGroup(long Active, long[] Members);
    public sealed record SavedLayout(LayoutType Default, LayoutState State, long Focus, string? Device, SavedGroup[]? Groups = null);
    public Dictionary<string, SavedLayout>? Layouts { get; init; }
    public Dictionary<string, string>? Displays { get; init; }

    public sealed record Entry(long Hwnd, uint Pid, string Workspace, bool Floating, bool Hidden, bool Layered, bool Pinned = false, Rect? PseudoSize = null);

    internal static readonly string FilePath = Path.Combine(Path.GetDirectoryName(Log.FilePath)!, "session.json");

    public static Session Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Session>(File.ReadAllText(path)) is { Visible: not null, Windows: not null } session)
                return session with { Visible = session.Visible.Where(n => Workspace.IsName(n) && n != Workspace.SpecialName).ToList(),
                    Windows = session.Windows.Where(w => w is { Hwnd: not 0, Pid: > 0 }).ToList() };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warn($"Cannot read {path}: {e.Message}");
        }
        return new([], []);
    }

    public bool Save(string path)
    {
        try
        {
            // Never leaves a half-written file behind.
            File.WriteAllText(path + ".new", JsonSerializer.Serialize(this));
            File.Move(path + ".new", path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Cannot write {path}", e);
            return false;
        }
    }

    /// <summary>Shows the windows that a HyprWin that did not exit normally left hidden or translucent.</summary>
    public static int Recover(string? path = null)
    {
        int count = 0;
        foreach (var w in Load(path ?? FilePath).Windows)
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
