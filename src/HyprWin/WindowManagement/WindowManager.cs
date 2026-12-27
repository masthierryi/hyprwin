using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using HyprWin.Core;
using HyprWin.Core.Layouts;
using HyprWin.Input;
using HyprWin.Logging;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

/// <summary>
/// Turns window events and commands into layout changes, and layout changes into window positions.
/// Everything here runs on the main thread, except <see cref="RestoreWindows"/> after a crash.
/// </summary>
internal sealed unsafe class WindowManager
{
    /// <summary>Apps that insist on their own position are corrected this often, then left alone.</summary>
    private const int MaxCorrections = 3;

    /// <summary>How far one key press moves or resizes, at 100% scaling.</summary>
    private const int KeyboardStep = 40;
    private const nint MouseTimer = 1;
    private const uint MouseTimerInterval = 50;

    private sealed class Monitor
    {
        public Rect Bounds, WorkArea;
        public double Scale = 1;
        public nint LastFocused;
        public required ILayout Layout;
        public LayoutType LayoutType;
    }

    private static readonly (uint Min, uint Max)[] EventRanges =
    [
        (EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND),
        (EVENT_SYSTEM_MOVESIZESTART, EVENT_SYSTEM_MOVESIZEEND),
        (EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND),
        (EVENT_OBJECT_DESTROY, EVENT_OBJECT_HIDE),
        (EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_NAMECHANGE),
        (EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED),
    ];

    private readonly nint _messageWindow;
    private readonly uint _keybindMessage;
    private readonly WinEventProc _onWinEvent; // a field, so the GC cannot collect it while Windows holds it
    private readonly List<nint> _eventHooks = [];
    private readonly Dictionary<nint, ManagedWindow> _windows = [];
    private readonly Dictionary<nint, Monitor> _monitors = [];
    private readonly HashSet<nint> _dirty = []; // monitors to arrange at the end of the current event
    private readonly Queue<(string Name, WindowInfo Window)> _events = []; // told to the config once we are done
    private Config _config;
    private KeyboardHook? _keyboard;
    private nint _active, _dragged, _hovered;
    private POINT _cursor;
    private Rect _dragStart;

    public WindowManager(Config config, nint messageWindow, uint keybindMessage)
    {
        (_config, _messageWindow, _keybindMessage) = (config, messageWindow, keybindMessage);
        _onWinEvent = OnWinEvent;
    }

    public bool Running { get; private set; }

    /// <summary>window_open, window_close and focus. Raised when our state is consistent, so handlers may run commands.</summary>
    public event Action<string, WindowInfo>? WindowEvent;

    public void Start()
    {
        if (Running) return;
        Running = true;
        _keyboard = new KeyboardHook(_config.Keybinds, _messageWindow, _keybindMessage);
        foreach (var (min, max) in EventRanges)
        {
            nint hook = SetWinEventHook(min, max, 0, _onWinEvent, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            if (hook == 0) throw new Win32Exception("SetWinEventHook failed");
            _eventHooks.Add(hook);
        }
        UpdateMouseTimer();
        UpdateMonitors();
        foreach (nint hwnd in EnumerateWindows()) Sync(hwnd);
        OnForeground(GetForegroundWindow());
        ArrangeDirty();
        _events.Clear(); // nothing was opened, it was already there
        Log.Info($"Managing {_windows.Count} windows on {_monitors.Count} monitors");
    }

    /// <summary>Stops managing and puts every window back where it was. Safe to call at any time.</summary>
    public void Stop()
    {
        if (!Running) return;
        Running = false;
        _keyboard?.Dispose();
        _keyboard = null;
        foreach (nint hook in _eventHooks) UnhookWinEvent(hook);
        _eventHooks.Clear();
        UpdateMouseTimer();
        foreach (var w in _windows.Values.Where(w => w.Fullscreen)) Taskbar.MarkFullscreen(w.Hwnd, false);
        RestoreWindows();
        foreach (var w in _windows.Values) w.Border.Dispose();
        _windows.Clear();
        _monitors.Clear();
        _dirty.Clear();
        _dragged = 0;
        Log.Info("Stopped, windows restored");
    }

    /// <summary>Switches to a new configuration without disturbing what did not change.</summary>
    public void ApplyConfig(Config config)
    {
        var old = _config;
        _config = config;
        if (!Running) return;
        _keyboard?.Dispose();
        _keyboard = new KeyboardHook(config.Keybinds, _messageWindow, _keybindMessage);
        UpdateMouseTimer();
        if ((config.Layout, config.SplitDirection, config.PreserveSplit, config.MasterRatio, config.MasterCount)
            != (old.Layout, old.SplitDirection, old.PreserveSplit, old.MasterRatio, old.MasterCount))
            foreach (nint monitor in _monitors.Keys) SetLayout(monitor, config.Layout);

        foreach (var w in _windows.Values.ToList())
        {
            var kind = WindowClassifier.Classify(w.Info, config);
            if (kind == WindowClassifier.Classify(w.Info, old)) continue; // keeps manually toggled windows as they are
            if (kind == WindowKind.Ignore)
            {
                Restore(w);
                Forget(w);
            }
            else if (w.Floating != (kind == WindowKind.Float)) ToggleFloating(w);
        }
        foreach (nint hwnd in EnumerateWindows()) Sync(hwnd); // windows that were ignored until now
        foreach (nint monitor in _monitors.Keys) _dirty.Add(monitor);
        ArrangeDirty();
        foreach (var w in _windows.Values) UpdateBorder(w);
        _events.Clear();
    }

    public void RestoreWindows()
    {
        foreach (var w in _windows.Values) Restore(w);
    }

    public static List<nint> EnumerateWindows()
    {
        List<nint> windows = [];
        EnumWindows((hwnd, _) => { windows.Add(hwnd); return true; }, 0);
        return windows;
    }

    // ---- Events -------------------------------------------------------------------------------

    private void OnWinEvent(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        const int OBJID_WINDOW = 0;
        if (idObject != OBJID_WINDOW || idChild != 0 || hwnd == 0 || !Running) return;
        try
        {
            _windows.TryGetValue(hwnd, out var known);
            switch (ev)
            {
                case EVENT_OBJECT_DESTROY:
                    if (known is not null) Forget(known);
                    break;
                case EVENT_SYSTEM_FOREGROUND:
                    Sync(hwnd);
                    OnForeground(hwnd);
                    break;
                case EVENT_SYSTEM_MOVESIZESTART:
                    (_dragged, _dragStart) = (hwnd, Window.Frame(hwnd));
                    break;
                case EVENT_SYSTEM_MOVESIZEEND:
                    _dragged = 0;
                    if (known is { Monitor: not 0 }) OnDragged(known);
                    break;
                case EVENT_OBJECT_LOCATIONCHANGE:
                    if (known is not null) OnLocationChange(known);
                    break;
                case EVENT_OBJECT_NAMECHANGE: // some windows are shown first and get their title later
                    if (known is null) Sync(hwnd);
                    break;
                default:
                    Sync(hwnd);
                    break;
            }
            Finish();
        }
        catch (Exception e) // an exception must not escape into the native caller
        {
            Log.Error($"Event 0x{ev:X} for window 0x{hwnd:X} failed", e);
        }
    }

    /// <summary>Brings our state for a window in line with what is on screen, whatever event got us here.</summary>
    private void Sync(nint hwnd)
    {
        bool shown = Window.IsShown(hwnd);
        if (!_windows.TryGetValue(hwnd, out var w))
        {
            if (!shown || GetAncestor(hwnd, GA_ROOT) != hwnd) return;
            var info = Window.Info(hwnd);
            var kind = WindowClassifier.Classify(info, _config);
            if (kind == WindowKind.Ignore) return;
            w = _windows[hwnd] = new ManagedWindow(hwnd, info) { Floating = kind == WindowKind.Float };
            Log.Info($"New window {w}: {kind}");
            _events.Enqueue(("window_open", info));
        }
        if (w.Shown == shown) return;

        Log.Debug($"{w} {(shown ? "shown" : "hidden")}");
        w.Shown = shown;
        if (!shown) Untile(w);
        else if (!w.Floating) Tile(w, MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST));
        UpdateBorder(w);
    }

    private void Forget(ManagedWindow w)
    {
        Log.Info($"Closed {w}");
        _events.Enqueue(("window_close", w.Info));
        Untile(w);
        w.Border.Dispose();
        _windows.Remove(w.Hwnd);
    }

    private void OnForeground(nint hwnd)
    {
        nint previous = _active;
        _active = hwnd;
        if (_windows.TryGetValue(previous, out var old)) UpdateBorder(old);
        if (!_windows.TryGetValue(hwnd, out var w)) return;
        if (_monitors.TryGetValue(w.Monitor, out var m)) m.LastFocused = hwnd;
        if (!KeepBelowFloating(w)) UpdateBorder(w);
        if (hwnd != previous) _events.Enqueue(("focus", Window.Info(hwnd)));
    }

    /// <summary>Activating a tiled window raises it above the floating ones, so put it back beneath them.</summary>
    private bool KeepBelowFloating(ManagedWindow w)
    {
        if (w.Monitor == 0 || w.Fullscreen || !w.Shown) return false;
        var order = EnumerateWindows(); // top to bottom
        int lowest = order.FindLastIndex(h => _windows.TryGetValue(h, out var f) && f is { Floating: true, Shown: true }
            && MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST) == w.Monitor
            && (GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOPMOST) == 0); // topmost windows stay above by themselves
        if (lowest <= order.IndexOf(w.Hwnd)) return false;
        // The border goes first: the window moves asynchronously and then ends up directly above it.
        UpdateBorder(w, above: order[lowest]);
        SetWindowPos(w.Hwnd, order[lowest], 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS);
        return true;
    }

    /// <summary>Focus follows mouse. Polled, because a mouse hook would delay every mouse movement in the system.</summary>
    public void OnMouseTimer()
    {
        if (!Running || !GetCursorPos(out var cursor) || (cursor.X, cursor.Y) == (_cursor.X, _cursor.Y)) return;
        _cursor = cursor;
        if (_dragged != 0 || GetAsyncKeyState(0x01) < 0 || GetAsyncKeyState(0x02) < 0) return; // a mouse button is down
        nint hwnd = GetAncestor(WindowFromPoint(cursor), GA_ROOT);
        if (hwnd == _hovered) return;
        _hovered = hwnd;
        nint foreground = GetForegroundWindow();
        if (hwnd == foreground || !_windows.TryGetValue(hwnd, out var w) || !IsWindowEnabled(hwnd)) return; // disabled: it has a modal dialog
        // Do not close the Start menu or a popup because the mouse passes over a window on its way there.
        if (foreground != 0 && !_windows.ContainsKey(foreground) && Window.Info(foreground).Class is not ("Progman" or "WorkerW")) return;
        Focus(w);
    }

    private void UpdateMouseTimer()
    {
        if (Running && _config.FocusFollowsMouse) SetTimer(_messageWindow, MouseTimer, MouseTimerInterval, 0);
        else KillTimer(_messageWindow, MouseTimer);
    }

    private void OnLocationChange(ManagedWindow w)
    {
        Sync(w.Hwnd);
        if ((w.Monitor != 0 || w.Fullscreen) && w.Hwnd != _dragged)
        {
            if (IsZoomed(w.Hwnd)) w.Corrections = 0;
            else if (w.Corrections < MaxCorrections && Window.Frame(w.Hwnd) != w.Target)
            {
                w.Corrections++;
                Position(w);
            }
        }
        UpdateBorder(w);
    }

    /// <summary>The user finished dragging a tiled window or one of its edges.</summary>
    private void OnDragged(ManagedWindow w)
    {
        if (IsZoomed(w.Hwnd)) return; // dropped at the top of the screen: Windows maximized it
        var from = _dragStart;
        var to = Window.Frame(w.Hwnd);
        int left = to.X - from.X, right = to.Right - from.Right, top = to.Y - from.Y, bottom = to.Bottom - from.Bottom;
        _dirty.Add(w.Monitor);
        w.Corrections = 0;

        // A resize moves at most one edge per axis; a move or an Aero Snap moves both.
        if ((left == 0 || right == 0) && (top == 0 || bottom == 0))
        {
            var layout = _monitors[w.Monitor].Layout;
            if (left != 0) layout.MoveEdge(w.Hwnd, Direction.Left, left);
            if (right != 0) layout.MoveEdge(w.Hwnd, Direction.Right, right);
            if (top != 0) layout.MoveEdge(w.Hwnd, Direction.Up, top);
            if (bottom != 0) layout.MoveEdge(w.Hwnd, Direction.Down, bottom);
            return;
        }

        GetCursorPos(out var cursor);
        nint monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
        var over = _windows.Values.FirstOrDefault(o => o != w && o.Monitor == monitor && o.Target.Contains(cursor.X, cursor.Y));
        if (monitor != w.Monitor) MoveToMonitor(w, monitor, over?.Hwnd ?? 0);
        else if (over is not null) _monitors[monitor].Layout.Swap(w.Hwnd, over.Hwnd);
    }

    /// <summary>Monitors were added, removed or resized, or the taskbar moved.</summary>
    public void OnDisplayChange()
    {
        if (!Running) return;
        UpdateMonitors();
        ArrangeDirty();
    }

    // ---- Commands -----------------------------------------------------------------------------

    public void Execute(string command, string arg)
    {
        if (!Running) return;
        Log.Debug($"Command: {command} {arg}");
        switch (command)
        {
            case "close": if (Active() is { } c) PostMessage(c.Hwnd, WM_CLOSE, 0, 0); break;
            case "togglefloating": if (Active() is { } f) ToggleFloating(f); break;
            case "movefocus": MoveFocus(Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "movewindow": if (Active() is { } m) MoveWindow(m, Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "resize": if (Active() is { } r) ResizeWindow(r, Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "fullscreen": if (Active() is { } s) ToggleFullscreen(s); break;
            case "layout": ChangeLayout(arg); break;
            case "exec": Exec(arg); break;
            default: Log.Warn($"Unknown command \"{command}\""); break;
        }
        Finish();
    }

    /// <summary>Commands only ever act on windows we manage, so never on the taskbar, desktop or other shell windows.</summary>
    private ManagedWindow? Active() => _windows.GetValueOrDefault(GetForegroundWindow());

    private void MoveFocus(Direction direction)
    {
        var shown = _windows.Values.Where(w => w.Shown).ToList();
        nint? next = Active() is { } active
            ? Geometry.Neighbor(Window.Frame(active.Hwnd), direction, shown.Where(w => w != active).Select(w => (w.Hwnd, Window.Frame(w.Hwnd))))
            : shown.FirstOrDefault()?.Hwnd;
        if (next is not { } hwnd) return;
        Focus(_windows[hwnd]);
        if (!_config.CursorWarping) return;
        var frame = Window.Frame(hwnd);
        SetCursorPos(frame.X + frame.Width / 2, frame.Y + frame.Height / 2);
    }

    private static void Focus(ManagedWindow w)
    {
        // Windows only lets the process that received the last input change the foreground window.
        SendKeys(0, ((ushort)0xE8, true));
        if (!SetForegroundWindow(w.Hwnd)) Log.Warn($"Windows refused to focus {w}");
    }

    private void MoveWindow(ManagedWindow w, Direction direction)
    {
        if (w.Fullscreen) return;
        if (w.Monitor == 0)
        {
            var (x, y) = Step(w, direction);
            Nudge(w, x, y, 0, 0);
            return;
        }
        nint? next = Geometry.Neighbor(w.Target, direction,
            _windows.Values.Where(o => o != w && o.Monitor != 0).Select(o => (o.Hwnd, o.Target)));
        if (next is { } hwnd && _windows[hwnd].Monitor == w.Monitor)
        {
            _monitors[w.Monitor].Layout.Swap(w.Hwnd, hwnd);
            _dirty.Add(w.Monitor);
            return;
        }
        nint? monitor = Geometry.Neighbor(_monitors[w.Monitor].Bounds, direction,
            _monitors.Where(m => m.Key != w.Monitor).Select(m => (m.Key, m.Value.Bounds)));
        if (monitor is { } target) MoveToMonitor(w, target, next ?? 0);
    }

    private void MoveToMonitor(ManagedWindow w, nint monitor, nint near)
    {
        Untile(w);
        Tile(w, monitor, near);
        if (w.Hwnd == _active) _monitors[monitor].LastFocused = w.Hwnd;
    }

    /// <summary>Moves the split next to a tiled window, or the right or bottom edge of a floating one.</summary>
    private void ResizeWindow(ManagedWindow w, Direction direction)
    {
        if (w.Fullscreen) return;
        var (x, y) = Step(w, direction);
        if (w.Monitor == 0)
        {
            Nudge(w, 0, 0, x, y);
            return;
        }
        var layout = _monitors[w.Monitor].Layout;
        if (x != 0 ? layout.MoveEdge(w.Hwnd, Direction.Right, x) || layout.MoveEdge(w.Hwnd, Direction.Left, x)
                   : layout.MoveEdge(w.Hwnd, Direction.Down, y) || layout.MoveEdge(w.Hwnd, Direction.Up, y))
            _dirty.Add(w.Monitor);
    }

    private (int X, int Y) Step(ManagedWindow w, Direction direction)
    {
        int step = _monitors.TryGetValue(MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST), out var m) ? Scaled(KeyboardStep, m) : KeyboardStep;
        return direction switch
        {
            Direction.Left => (-step, 0),
            Direction.Right => (step, 0),
            Direction.Up => (0, -step),
            _ => (0, step),
        };
    }

    private static void Nudge(ManagedWindow w, int x, int y, int width, int height)
    {
        if (IsZoomed(w.Hwnd)) return;
        var r = Window.OuterRect(w.Hwnd);
        SetWindowPos(w.Hwnd, 0, r.X + x, r.Y + y, Math.Max(100, r.Width + width), Math.Max(100, r.Height + height),
            SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    private void ToggleFullscreen(ManagedWindow w)
    {
        nint monitor = MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST);
        if (!w.Shown || !_monitors.TryGetValue(monitor, out var m)) return;
        w.Fullscreen = !w.Fullscreen;
        w.Corrections = 0;
        Taskbar.MarkFullscreen(w.Hwnd, w.Fullscreen);
        if (w.Fullscreen)
        {
            PrepareToMove(w);
            SetWindowPos(w.Hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS); // above floating windows
        }
        if (w.Monitor != 0) _dirty.Add(w.Monitor);
        else if (w.Fullscreen)
        {
            w.Target = m.Bounds;
            Position(w);
        }
        else Restore(w);
        if (w.Fullscreen || !KeepBelowFloating(w)) UpdateBorder(w);
    }

    private void ChangeLayout(string arg)
    {
        nint id = MonitorFromWindow(GetForegroundWindow(), MONITOR_DEFAULTTONEAREST);
        if (!_monitors.TryGetValue(id, out var m)) return;
        SetLayout(id, Enum.TryParse<LayoutType>(arg, ignoreCase: true, out var kind) ? kind
            : m.LayoutType == LayoutType.Dwindle ? LayoutType.Master : LayoutType.Dwindle);
    }

    private void SetLayout(nint monitor, LayoutType kind)
    {
        var m = _monitors[monitor];
        var layout = _config.CreateLayout(kind);
        nint last = 0;
        foreach (nint window in m.Layout.Windows.ToList())
        {
            layout.Add(window, last);
            last = window;
        }
        (m.Layout, m.LayoutType) = (layout, kind);
        _dirty.Add(monitor);
    }

    private void ToggleFloating(ManagedWindow w)
    {
        if (w.Fullscreen) ToggleFullscreen(w);
        w.Floating = !w.Floating;
        if (w.Floating)
        {
            Untile(w);
            Restore(w);
        }
        else if (w.Shown) Tile(w, MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST));
        UpdateBorder(w);
    }

    private static void Exec(string command)
    {
        try
        {
            command = Environment.ExpandEnvironmentVariables(command);
            var (file, args) = File.Exists(command) ? (command, "") : Commands.SplitCommandLine(command);
            using var _ = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Log.Warn($"Cannot start \"{command}\": {e.Message}");
        }
    }

    // ---- Tiling -------------------------------------------------------------------------------

    private void Tile(ManagedWindow w, nint monitor, nint near = 0)
    {
        if (!_monitors.TryGetValue(monitor, out var m)) return;
        PrepareToMove(w);
        w.Monitor = monitor;
        w.Corrections = 0;
        m.Layout.Add(w.Hwnd, near != 0 ? near : m.LastFocused);
        _dirty.Add(monitor);
    }

    private static void PrepareToMove(ManagedWindow w)
    {
        if (w.Original is null)
        {
            var placement = new WINDOWPLACEMENT { Length = (uint)sizeof(WINDOWPLACEMENT) };
            if (GetWindowPlacement(w.Hwnd, ref placement)) w.Original = placement;
        }
        if (IsZoomed(w.Hwnd)) ShowWindowAsync(w.Hwnd, SW_SHOWNOACTIVATE); // un-maximize without stealing focus
    }

    private void Untile(ManagedWindow w)
    {
        if (_monitors.TryGetValue(w.Monitor, out var m))
        {
            m.Layout.Remove(w.Hwnd);
            _dirty.Add(w.Monitor);
        }
        w.Monitor = 0;
    }

    private void Finish()
    {
        ArrangeDirty();
        while (_events.TryDequeue(out var e)) WindowEvent?.Invoke(e.Name, e.Window);
    }

    private void ArrangeDirty()
    {
        while (_dirty.Count > 0)
        {
            nint id = _dirty.First();
            _dirty.Remove(id);
            if (_monitors.TryGetValue(id, out var m)) Arrange(m);
        }
    }

    private void Arrange(Monitor m)
    {
        var boxes = m.Layout.Arrange(m.WorkArea);
        bool gaps = !(_config.SmartGaps && boxes.Count == 1);
        int inner = gaps ? Scaled(_config.GapsIn, m) : 0, outer = gaps ? Scaled(_config.GapsOut, m) : 0;
        foreach (var (hwnd, box) in boxes)
        {
            var w = _windows[hwnd];
            var target = w.Fullscreen ? m.Bounds : Geometry.ApplyGaps(box, m.WorkArea, inner, outer);
            if (target != w.Target) w.Corrections = 0;
            w.Target = target;
            if (!Position(w))
            {
                // Typically an elevated window: Windows forbids a normal process to move it.
                Log.Warn($"Cannot move {w} ({Marshal.GetLastPInvokeErrorMessage()}), leaving it floating. Is it running as administrator?");
                w.Floating = true;
                w.Original = null;
                Untile(w); // marks this monitor dirty, so the others are arranged again without it
            }
            UpdateBorder(w);
        }
    }

    /// <summary>Asks the window to go to its target. False if Windows does not allow us to move it.</summary>
    private bool Position(ManagedWindow w)
    {
        if (IsZoomed(w.Hwnd) || IsFullscreen(w)) return true;
        Rect frame = Window.Frame(w.Hwnd), outer = Window.OuterRect(w.Hwnd), t = w.Target;
        if (frame == t) return true;
        w.Requested = t;
        // Async, so that a hung application cannot hang us.
        return SetWindowPos(w.Hwnd, 0,
            t.X - (frame.X - outer.X), t.Y - (frame.Y - outer.Y),
            t.Width + outer.Width - frame.Width, t.Height + outer.Height - frame.Height,
            SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS);
    }

    /// <summary>The app made itself fullscreen (F11, video, game).</summary>
    private bool IsFullscreen(ManagedWindow w) =>
        _monitors.TryGetValue(MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST), out var m)
        && m.Bounds != w.Requested && Window.OuterRect(w.Hwnd) == m.Bounds;

    private static void Restore(ManagedWindow w)
    {
        if (w.Original is not { } placement) return;
        w.Original = null;
        if (!IsWindow(w.Hwnd)) return;
        bool maximized = placement.ShowCmd == SW_SHOWMAXIMIZED;
        placement.Flags = WPF_ASYNCWINDOWPLACEMENT;
        placement.ShowCmd = !IsWindowVisible(w.Hwnd) ? SW_HIDE // it went to the tray, leave it there
            : IsIconic(w.Hwnd) ? SW_SHOWMINNOACTIVE
            : maximized && !w.Floating ? SW_SHOWMAXIMIZED
            : SW_SHOWNOACTIVATE;
        if (maximized && placement.ShowCmd == SW_SHOWMINNOACTIVE) placement.Flags |= WPF_RESTORETOMAXIMIZED;
        if (!SetWindowPlacement(w.Hwnd, placement)) Log.Warn($"Cannot restore {w}: {Marshal.GetLastPInvokeErrorMessage()}");
    }

    /// <param name="above">See <see cref="Rendering.BorderWindow.Show"/>.</param>
    private void UpdateBorder(ManagedWindow w, nint above = 0)
    {
        if (!_monitors.TryGetValue(MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST), out var m)) return;
        bool alone = _config.SmartGaps && w.Monitor != 0 && m.Layout.Windows.Take(2).Count() == 1;
        if (_config.BorderSize <= 0 || !w.Shown || alone || w.Fullscreen || IsZoomed(w.Hwnd) || IsFullscreen(w))
        {
            w.Border.Hide();
            return;
        }
        // Windows 11 rounds the corners of top-level windows by 8px; Windows 10 does not round them.
        int radius = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) ? Scaled(8, m) : 0;
        w.Border.Show(above != 0 ? above : w.Hwnd, Window.Frame(w.Hwnd), Scaled(_config.BorderSize, m), radius,
            w.Hwnd == _active ? _config.ActiveBorder : _config.InactiveBorder);
    }

    // ---- Monitors -----------------------------------------------------------------------------

    private void UpdateMonitors()
    {
        List<nint> present = [];
        EnumDisplayMonitors(0, 0, (id, _, _, _) => { present.Add(id); return true; }, 0);
        if (present.Count == 0) return; // happens briefly while displays are being switched

        foreach (nint id in present)
        {
            var info = new MONITORINFO { Size = (uint)sizeof(MONITORINFO) };
            if (!GetMonitorInfo(id, ref info)) continue;
            if (!_monitors.TryGetValue(id, out var m)) m = _monitors[id] = new Monitor { Layout = _config.CreateLayout(_config.Layout), LayoutType = _config.Layout };
            m.Bounds = Window.ToRect(info.Monitor);
            m.WorkArea = Window.ToRect(info.Work);
            m.Scale = GetDpiForMonitor(id, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1;
            _dirty.Add(id);
            Log.Info($"Monitor 0x{id:X}: {m.Bounds.Width}x{m.Bounds.Height} at {m.Bounds.X},{m.Bounds.Y}, scale {m.Scale:0.##}");
        }

        foreach (nint gone in _monitors.Keys.Except(present).ToList())
        {
            Log.Info($"Monitor 0x{gone:X} is gone");
            _monitors.Remove(gone);
            foreach (var w in _windows.Values.Where(w => w.Monitor == gone))
                Tile(w, MonitorFromWindow(w.Hwnd, MONITOR_DEFAULTTONEAREST));
        }
    }

    private static int Scaled(int size, Monitor m) => (int)Math.Round(size * m.Scale);
}
