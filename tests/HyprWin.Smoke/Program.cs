// End-to-end test: opens real windows, runs the real hyprwin.exe, presses real keys, and checks where
// the windows end up. Usage: HyprWin.Smoke <path to hyprwin.exe>. Do not touch the keyboard meanwhile.
using System.Diagnostics;
using HyprWin.Core;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

const ushort Shift = 0x10, Ctrl = 0x11, Alt = 0x12, Win = 0x5B, Left = 0x25, Right = 0x27;
const uint WS_OVERLAPPEDWINDOW = 0xCF0000, WS_VISIBLE = 0x10000000, WS_CAPTION = 0xC00000, WS_SYSMENU = 0x80000;

int failures = 0;
WndProc proc = (hwnd, msg, w, l) => DefWindowProc(hwnd, msg, w, l);
RegisterClass("HyprWinSmoke", proc);

nint a = Open("A", WS_OVERLAPPEDWINDOW, 60), b = Open("B", WS_OVERLAPPEDWINDOW, 120), c = Open("C", WS_OVERLAPPEDWINDOW, 180);
nint dialog = Open("Dialog", WS_CAPTION | WS_SYSMENU, 240);
nint tool = Open("Tool", WS_OVERLAPPEDWINDOW, 300, WS_EX_TOOLWINDOW);
nint[] all = [a, b, c, dialog, tool];
var before = all.ToDictionary(w => w, Window.OuterRect);

using var hyprwin = Process.Start(new ProcessStartInfo(args[0], "--debug") { UseShellExecute = false })!;
try
{
    Check("open windows are tiled", () => Tiled(a, b, c));
    Check("dialogs and tool windows are left alone", () => Unmoved(dialog, tool));

    nint d = Open("D", WS_OVERLAPPEDWINDOW, 360);
    before[d] = new Rect(360, 360, 500, 400);
    Check("a new window is tiled", () => Tiled(a, b, c, d));

    var (x, y) = LeftAndRightNeighbours(a, b, c, d);
    Focus(x);
    Press(Win, Right);
    Check("SUPER+Right moves the focus", () => GetForegroundWindow() == y);

    var (rx, ry) = (Window.Frame(x), Window.Frame(y));
    Press(Win, Shift, Left);
    Check("SUPER+SHIFT+Left swaps windows", () => Window.Frame(x) == ry && Window.Frame(y) == rx);

    Press(Win, 'V');
    nint[] others = new[] { a, b, c, d }.Where(w => w != y).ToArray();
    Check("SUPER+V floats a window back at its old place", () => Unmoved(y) && Tiled(others));
    Press(Win, 'V');
    Check("SUPER+V tiles it again", () => Tiled(a, b, c, d));

    ShowWindowAsync(y, SW_SHOWMINNOACTIVE);
    Check("minimizing gives the space to the others", () => IsIconic(y) && Tiled(others));
    ShowWindowAsync(y, SW_SHOWNOACTIVATE);
    Check("restoring brings it back", () => Tiled(a, b, c, d));

    SetWindowPos(x, 0, 700, 30, 300, 200, SWP_NOZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    Check("a window that moves itself is put back", () => Tiled(a, b, c, d));

    Focus(y);
    Press(Win, 'Q');
    Check("SUPER+Q closes a window and the rest fill in", () => !IsWindow(y) && Tiled(others));
    nint[] rest = others.Append(dialog).Append(tool).ToArray();

    Press(Ctrl, Alt, Shift, 'P');
    Check("Ctrl+Alt+Shift+P restores every window", () => Unmoved(rest));
    Press(Ctrl, Alt, Shift, 'P');
    Check("Ctrl+Alt+Shift+P again resumes tiling", () => Tiled(others));

    Press(Ctrl, Alt, Shift, 'Q');
    Check("Ctrl+Alt+Shift+Q exits cleanly", () => hyprwin.HasExited && hyprwin.ExitCode == 0);
    Check("and restores every window", () => Unmoved(rest));
}
finally
{
    if (!hyprwin.HasExited) hyprwin.Kill();
}
Console.WriteLine(failures == 0 ? "All passed" : $"{failures} FAILED");
GC.KeepAlive(proc);
return failures;

// Each window gets its own thread, like windows of separate applications.
nint Open(string title, uint style, int at, uint exStyle = 0)
{
    var created = new TaskCompletionSource<nint>();
    new Thread(() =>
    {
        created.SetResult(CreateWindowEx(exStyle, "HyprWinSmoke", title, style | WS_VISIBLE, at, at, 500, 400, 0, 0, GetModuleHandle(0), 0));
        RunMessageLoop();
    }) { IsBackground = true }.Start();
    return created.Task.Result;
}

void Check(string what, Func<bool> condition)
{
    var clock = Stopwatch.StartNew();
    bool ok;
    // It must become true and still be true a moment later.
    while (!(ok = condition() && Settled() && condition()) && clock.ElapsedMilliseconds < 8000) Thread.Sleep(50);
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what} ({clock.ElapsedMilliseconds} ms)");
    if (ok) return;
    failures++;
    foreach (nint w in EnumWindowsOfThisProcess()) Console.WriteLine($"       {Window.Info(w).Title}: {Window.Frame(w)}");
}

bool Settled() { Thread.Sleep(250); return true; }

IEnumerable<nint> EnumWindowsOfThisProcess() => all.Where(IsWindow);

bool Unmoved(params nint[] windows) => windows.All(w => Window.OuterRect(w) == before[w]);

// Inside the work area with the outer gap around them, and not overlapping.
bool Tiled(params nint[] windows)
{
    var frames = windows.Select(Window.Frame).ToList();
    var info = new MONITORINFO { Size = 40 };
    GetMonitorInfo(MonitorFromWindow(windows[0], MONITOR_DEFAULTTONEAREST), ref info);
    var area = Window.ToRect(info.Work);
    return frames.All(f => f.X >= area.X + 10 && f.Y >= area.Y + 10 && f.Right <= area.Right - 10 && f.Bottom <= area.Bottom - 10)
        && frames.Min(f => f.X) == area.X + 10 && frames.Max(f => f.Right) == area.Right - 10
        && !frames.Where((f, i) => frames.Skip(i + 1).Any(g => f.X < g.Right && g.X < f.Right && f.Y < g.Bottom && g.Y < f.Bottom)).Any();
}

(nint, nint) LeftAndRightNeighbours(params nint[] windows)
{
    foreach (nint w in windows)
        if (Geometry.Neighbor(Window.Frame(w), Direction.Right, windows.Where(o => o != w).Select(o => (o, Window.Frame(o)))) is { } right)
            return (w, right);
    throw new InvalidOperationException("no windows side by side");
}

void Focus(nint hwnd)
{
    SendKeys(0, ((ushort)0xE8, true)); // Windows only lets the process with the last input change the focus
    SetForegroundWindow(hwnd);
    Check($"(focus {Window.Info(hwnd).Title})", () => GetForegroundWindow() == hwnd);
}

static void Press(params ushort[] keys)
{
    foreach (ushort k in keys) { SendKeys(0, (k, false)); Thread.Sleep(20); }
    foreach (ushort k in keys.Reverse()) { SendKeys(0, (k, true)); Thread.Sleep(20); }
}
