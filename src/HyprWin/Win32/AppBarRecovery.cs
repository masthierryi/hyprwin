using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin.Win32;

/// <summary>A killed process receives no OnClosed. Let the recovery child remove
/// just the orphan registrations, then have Explorer recalculate the work area.</summary>
internal static unsafe class AppBarRecovery
{
    private static string Marker(int pid) => Log.FilePath + $".bars-{pid}";
    private static readonly WndProc Proc = DefWindowProc;

    public static void Record(nint hwnd)
    {
        try { File.AppendAllText(Marker(Environment.ProcessId), $"{hwnd}\n"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Warn(e.Message); }
    }

    public static bool Orphan(nint hwnd) => hwnd != 0 && !IsWindow(hwnd);

    public static void Cleanup(int pid, bool crashed)
    {
        var path = Marker(pid);
        try
        {
            if (!File.Exists(path)) return;
            var entries = File.ReadAllLines(path);
            File.Delete(path);
            if (!crashed) return;
            bool removed = false;
            foreach (var line in entries)
            {
                if (!nint.TryParse(line, out var hwnd) || !Orphan(hwnd)) continue;
                var data = new APPBARDATA { Hwnd = hwnd, Size = (uint)sizeof(APPBARDATA) };
                SHAppBarMessage(ABM_REMOVE, ref data);
                removed = true;
            }
            if (removed && Environment.OSVersion.Version.Build == 20348) Refresh();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Warn(e.Message);
        }
    }

    private static void Refresh()
    {
        // Server 2022 can retain the inset until a live appbar unregisters.
        // Cycle an invisible zero-height reservation, never write SPI_SETWORKAREA.
        const string name = "HyprWinAppBarCleanup";
        RegisterClass(name, Proc);
        var hwnd = CreateWindowEx(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, name, "", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0);
        if (hwnd == 0) return;
        try
        {
            var data = new APPBARDATA { Hwnd = hwnd, Size = (uint)sizeof(APPBARDATA), Edge = 1, CallbackMessage = WM_APP + 25 };
            if (SHAppBarMessage(ABM_NEW, ref data) == 0) return;
            try
            {
                data.Rect.Right = GetSystemMetrics(0);
                data.Rect.Bottom = GetSystemMetrics(1);
                SHAppBarMessage(ABM_QUERYPOS, ref data);
                data.Rect.Bottom = data.Rect.Top;
                SHAppBarMessage(ABM_SETPOS, ref data);
            }
            finally { SHAppBarMessage(ABM_REMOVE, ref data); }
        }
        finally { DestroyWindow(hwnd); }
    }
}
