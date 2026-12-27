using HyprWin.Core;
using static HyprWin.Win32.Native;

namespace HyprWin.Rendering;

/// <summary>
/// A coloured frame drawn around a window: a click-through window of ours, kept directly beneath it and
/// cut to the shape of the border. DWMWA_BORDER_COLOR is not used because it needs Windows 11 and has a fixed width.
/// </summary>
// shortcut: region edges are not anti-aliased and colours are solid, replace with Direct2D in milestone 6
internal sealed class BorderWindow : IDisposable
{
    private const string ClassName = "HyprWinBorder";
    private static readonly Dictionary<nint, uint> Colors = [];
    private static readonly WndProc Proc = OnMessage;

    private readonly nint _hwnd;
    private bool _visible;
    private (Rect Frame, int Size) _shape;

    static BorderWindow() => RegisterClass(ClassName, Proc);

    public BorderWindow()
    {
        _hwnd = CreateWindowEx(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            ClassName, "", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0);
        SetLayeredWindowAttributes(_hwnd, 0, 255, LWA_ALPHA);
    }

    /// <summary>The handle while it is on screen, else 0.</summary>
    public nint Hwnd => _visible ? _hwnd : 0;

    /// <param name="above">The window directly above the border: normally the one being framed.</param>
    /// <param name="rgb">0xRRGGBB</param>
    /// <param name="radius">Corner radius of the window being framed.</param>
    public void Show(nint above, Rect frame, int size, int radius, uint rgb)
    {
        int width = frame.Width + 2 * size, height = frame.Height + 2 * size;
        if (_shape != (frame, size))
        {
            // The hole is 1px smaller than the window so that no gap shows between the two.
            nint region = CreateRoundRectRgn(0, 0, width + 1, height + 1, Diameter(radius + size), Diameter(radius + size));
            nint hole = CreateRoundRectRgn(size + 1, size + 1, width - size, height - size, Diameter(radius), Diameter(radius));
            CombineRgn(region, region, hole, RGN_DIFF);
            DeleteObject(hole);
            SetWindowRgn(_hwnd, region, true); // the system owns the region from here on
            _shape = (frame, size);
        }
        if (!Colors.TryGetValue(_hwnd, out uint old) || old != rgb)
        {
            Colors[_hwnd] = rgb;
            InvalidateRect(_hwnd, 0, true);
        }
        SetWindowPos(_hwnd, above, frame.X - size, frame.Y - size, width, height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        _visible = true;

        int Diameter(int r) => radius == 0 ? 0 : 2 * r;
    }

    public void Hide()
    {
        if (_visible) ShowWindow(_hwnd, SW_HIDE);
        _visible = false;
    }

    public void Dispose()
    {
        DestroyWindow(_hwnd);
        Colors.Remove(_hwnd);
    }

    private static nint OnMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg != WM_ERASEBKGND || !Colors.TryGetValue(hwnd, out uint rgb)) return DefWindowProc(hwnd, msg, wParam, lParam);
        nint brush = CreateSolidBrush((rgb & 0xFF) << 16 | rgb & 0xFF00 | rgb >> 16); // COLORREF is 0xBBGGRR
        FillRect(wParam, new RECT { Right = short.MaxValue, Bottom = short.MaxValue }, brush);
        DeleteObject(brush);
        return 1;
    }
}
