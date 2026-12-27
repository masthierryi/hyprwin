using HyprWin.Logging;
using static HyprWin.Win32.Native;

namespace HyprWin.UI;

/// <summary>The icon next to the clock, with a menu. Runs on the main thread and needs nothing but Win32.</summary>
internal sealed unsafe class TrayIcon(nint window)
{
    public const uint Message = WM_APP + 4;
    private const uint Add = 0, Modify = 1, Delete = 2;
    private bool _shown;

    /// <param name="again">Explorer was restarted and has forgotten the icon.</param>
    public void Show(bool show, bool paused, bool again = false)
    {
        if (again) _shown = false;
        if (!show && !_shown) return;
        var data = new NOTIFYICONDATAW { Size = (uint)sizeof(NOTIFYICONDATAW), Hwnd = window, Id = 1, Flags = 1 | 2 | 4, CallbackMessage = Message }; // message, icon, tip
        data.Icon = LoadImage(GetModuleHandle(0), 32512, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x8000); // the program's icon in the small size, shared
        string tip = paused ? "HyprWin (paused)" : "HyprWin";
        tip.CopyTo(new Span<char>(data.Tip, 128));
        if (!ShellNotifyIcon(!show ? Delete : _shown ? Modify : Add, data)) Log.Debug("Shell_NotifyIcon failed");
        _shown = show;
    }

    /// <returns>The number of the chosen item, counted from 1, or 0.</returns>
    public int Menu(params string[] items)
    {
        nint menu = CreatePopupMenu();
        for (int i = 0; i < items.Length; i++) AppendMenu(menu, 0, i + 1, items[i]);
        GetCursorPos(out var cursor);
        SetForegroundWindow(window); // or the menu does not close when clicking elsewhere
        int chosen = TrackPopupMenu(menu, 0x100, cursor.X, cursor.Y, 0, window, 0); // TPM_RETURNCMD
        DestroyMenu(menu);
        return chosen;
    }
}
