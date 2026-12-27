using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.Rendering;

/// <summary>A message across the top of the main monitor, for config problems. Never takes the focus; a click closes it.</summary>
internal static class Banner
{
    private const string ClassName = "HyprWinBanner";
    private static readonly WndProc Proc = OnMessage;
    private static nint _hwnd, _font;
    private static int _padding;
    private static string _text = "";

    public static void Show(string text)
    {
        nint monitor = MonitorFromPoint(default, MONITOR_DEFAULTTONEAREST); // 0,0 is always on the main monitor
        var info = new MONITORINFO { Size = 40 };
        if (!GetMonitorInfo(monitor, ref info)) return;
        double scale = GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
        if (_hwnd == 0)
        {
            RegisterClass(ClassName, Proc);
            _hwnd = CreateWindowEx(WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, ClassName, "HyprWin", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0);
        }
        if (_font != 0) DeleteObject(_font);
        _font = CreateFont((int)(-14 * scale), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        _text = text + "\n(click to close)";

        var area = Window.ToRect(info.Work);
        _padding = (int)(10 * scale);
        var bounds = new RECT { Right = area.Width - 2 * _padding };
        nint hdc = GetDC(_hwnd);
        Draw(hdc, ref bounds, DT_CALCRECT);
        ReleaseDC(_hwnd, hdc);
        SetWindowPos(_hwnd, 0, area.X, area.Y, area.Width, bounds.Bottom + 2 * _padding, SWP_NOZORDER | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        InvalidateRect(_hwnd, 0, true);
    }

    public static void Hide()
    {
        if (_hwnd != 0) ShowWindow(_hwnd, SW_HIDE);
    }

    private static void Draw(nint hdc, ref RECT bounds, uint flags)
    {
        nint old = SelectObject(hdc, _font);
        DrawText(hdc, _text, -1, ref bounds, DT_WORDBREAK | DT_NOPREFIX | flags);
        SelectObject(hdc, old);
    }

    private static nint OnMessage(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case WM_ERASEBKGND: // paints everything: the window has no other content
                GetWindowRect(hwnd, out var r);
                var client = new RECT { Right = r.Right - r.Left, Bottom = r.Bottom - r.Top };
                nint brush = CreateSolidBrush(0x2A1BA8); // 0xBBGGRR
                FillRect(wParam, client, brush);
                DeleteObject(brush);
                SetBkMode(wParam, 1); // transparent
                SetTextColor(wParam, 0xFFFFFF);
                var text = new RECT { Left = _padding, Top = _padding, Right = client.Right - _padding, Bottom = client.Bottom };
                Draw(wParam, ref text, 0);
                return 1;
            case WM_LBUTTONDOWN:
                Hide();
                return 0;
            default:
                return DefWindowProc(hwnd, msg, wParam, lParam);
        }
    }
}
