using HyprWin.Core;
using HyprWin.Rendering;
using HyprWin.Win32;

namespace HyprWin.WindowManagement;

internal sealed class ManagedWindow(nint hwnd, WindowInfo info)
{
    public nint Hwnd { get; } = hwnd;
    public WindowInfo Info { get; } = info;
    public bool Floating { get; set; }
    public bool Shown { get; set; }

    /// <summary>We made it cover the monitor. Apps that do so themselves (F11) are detected separately.</summary>
    public bool Fullscreen { get; set; }

    /// <summary>The monitor whose layout holds this window, or 0 while it is floating or not shown.</summary>
    public nint Monitor { get; set; }

    /// <summary>Where the layout wants the window. Only meaningful while <see cref="Monitor"/> is set or it is fullscreen.</summary>
    public Rect Target { get; set; }

    /// <summary>The last position we asked for.</summary>
    public Rect Requested { get; set; }

    /// <summary>How often we re-applied the current target after the app moved itself.</summary>
    public int Corrections { get; set; }

    /// <summary>Placement from before we tiled the window; restored when it floats or HyprWin stops.</summary>
    public Native.WINDOWPLACEMENT? Original { get; set; }

    public BorderWindow Border { get; } = new();

    public override string ToString() => $"0x{Hwnd:X} {Info.Process} \"{Info.Title}\"";
}
