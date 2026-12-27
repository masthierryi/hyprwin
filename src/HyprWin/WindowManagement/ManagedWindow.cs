using HyprWin.Core;
using HyprWin.Rendering;
using HyprWin.Win32;

namespace HyprWin.WindowManagement;

internal sealed class ManagedWindow(nint hwnd, WindowInfo info, Workspace workspace)
{
    public nint Hwnd { get; } = hwnd;
    public WindowInfo Info { get; } = info;
    public Workspace Workspace { get; set; } = workspace;
    public bool Floating { get; set; }

    /// <summary>In the layout of its workspace: not floating, and shown.</summary>
    public bool Tiled { get; set; }

    /// <summary>The app wants it on screen: not minimized, not closed to the tray. Stays true while its workspace is hidden.</summary>
    public bool Shown { get; set; }

    /// <summary>We hid it, because its workspace is not visible.</summary>
    public bool Hidden { get; set; }

    /// <summary>Windows does not let us control it (it runs as administrator), so it stays on screen on every workspace.</summary>
    public bool Sticky { get; set; }

    public bool OnScreen => Shown && (Sticky || Workspace.Visible);

    /// <summary>We made it cover the monitor. Apps that do so themselves (F11) are detected separately.</summary>
    public bool Fullscreen { get; set; }

    /// <summary>Where the layout wants the window. Only meaningful while it is tiled or fullscreen.</summary>
    public Rect Target { get; set; }

    /// <summary>The last position we asked for.</summary>
    public Rect Requested { get; set; }

    /// <summary>How often we re-applied the current target after the app moved itself.</summary>
    public int Corrections { get; set; }

    /// <summary>Placement from before we tiled the window; restored when it floats or HyprWin stops.</summary>
    public Native.WINDOWPLACEMENT? Original { get; set; }

    /// <summary>The invisible resize border around the frame, as offsets of the outer rectangle. Cannot be asked for hidden windows.</summary>
    public Rect Margins { get; set; }

    public BorderWindow Border { get; } = new();

    public override string ToString() => $"0x{Hwnd:X} {Info.Process} \"{Info.Title}\"";
}
