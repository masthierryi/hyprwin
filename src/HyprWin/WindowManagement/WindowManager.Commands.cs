using System.ComponentModel;
using System.Diagnostics;
using HyprWin.Core;
using HyprWin.Core.Layouts;
using HyprWin.Logging;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

/// <summary>What shortcuts and scripts can do.</summary>
internal sealed unsafe partial class WindowManager
{
    public void Execute(string command, string arg)
    {
        if (!Running) return;
        EndGesture();
        Log.Debug($"Command: {command} {arg}");
        switch (command)
        {
            case "close": if (Active() is { } c) PostMessage(c.Hwnd, WM_CLOSE, 0, 0); break;
            case "togglefloating": if (Active() is { } f) ToggleFloating(f); break;
            case "movefocus": MoveFocus(Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "movewindow": if (Active() is { } m) MoveWindow(m, Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "resize": if (Active() is { } r) ResizeWindow(r, Enum.Parse<Direction>(arg, ignoreCase: true)); break;
            case "fullscreen": if (Active() is { } s) ToggleFullscreen(s); break;
            case "togglesplit":
                if (Active() is { Tiled: true, Workspace.Layout: DwindleLayout layout } tile && layout.ToggleSplit(tile.Hwnd))
                    _dirty.Add(tile.Workspace);
                break;
            case "layout": ChangeLayout(arg); break;
            case "workspace": SwitchTo(_spaces.Find(arg)); break;
            case "movetoworkspace": if (Active() is { } t) SendToWorkspace(t, _spaces.Find(arg), follow: true); break;
            case "movetoworkspacesilent": if (Active() is { } u) SendToWorkspace(u, _spaces.Find(arg), follow: false); break;
            case "togglespecialworkspace": ToggleSpecial(); break;
            case "wallpaper": SetWallpaperAsync(Environment.ExpandEnvironmentVariables(arg), null); break;
            case "exec": Exec(arg); break;
            default: Log.Warn($"Unknown command \"{command}\""); break;
        }
        Finish();
    }

    /// <summary>Commands only ever act on windows we manage, so never on the taskbar, desktop or other shell windows.</summary>
    private ManagedWindow? Active() => _windows.GetValueOrDefault(GetForegroundWindow()) is { OnScreen: true } w ? w : null;

    private void MoveFocus(Direction direction)
    {
        var active = Active();
        bool special = active is { Workspace.IsSpecial: true };
        var shown = _windows.Values.Where(w => w.OnScreen && w != active && w.Workspace.IsSpecial == special).ToList();
        nint? next = active is not null
            ? Geometry.Neighbor(active.Place, direction, shown.Select(w => (w.Hwnd, w.Place)))
            : shown.Find(w => w.Workspace == _spaces.Focused.Active)?.Hwnd;
        if (next is not { } hwnd)
        {
            if (!special && NeighborOutput(_spaces.Focused, direction) is { } output) SwitchTo(output.Active);
            return;
        }
        Focus(_windows[hwnd]);
        if (!_config.CursorWarping) return;
        var frame = _windows[hwnd].Place;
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
        if (!w.Tiled)
        {
            var (x, y) = Step(w, direction);
            AdoptOutput(w, Nudge(w, x, y, 0, 0));
            return;
        }
        nint? next = Geometry.Neighbor(w.Target, direction,
            _windows.Values.Where(o => o != w && o.Tiled && o.OnScreen && o.Workspace.IsSpecial == w.Workspace.IsSpecial).Select(o => (o.Hwnd, o.Target)));
        if (next is { } hwnd && _windows[hwnd].Workspace == w.Workspace)
        {
            w.Workspace.Layout.Swap(w.Hwnd, hwnd);
            _dirty.Add(w.Workspace);
        }
        else if (!w.Workspace.IsSpecial && NeighborOutput(w.Workspace.Output!, direction) is { } output)
        {
            MoveToWorkspace(w, output.Active, next ?? 0);
            _spaces.Focused = output;
        }
    }

    private Output? NeighborOutput(Output from, Direction direction)
    {
        var outputs = _spaces.Outputs;
        return Geometry.Neighbor(from.Bounds, direction, outputs.Select((o, i) => ((nint)i, o.Bounds)).Where(o => outputs[(int)o.Item1] != from)) is { } index
            ? outputs[(int)index] : null;
    }

    private void SendToWorkspace(ManagedWindow w, Workspace target, bool follow)
    {
        var source = w.Workspace;
        if (target == source || w.Sticky) return;
        MoveToWorkspace(w, target);
        if (follow) SwitchTo(target);
        else
        {
            target.LastFocused = w.Hwnd;
            ShowAndHide(source);
        }
    }

    private void ToggleSpecial()
    {
        if (!_spaces.Special.Visible)
        {
            SwitchTo(_spaces.Special);
            return;
        }
        _spaces.HideSpecial();
        _slide = (0, -1);
        ShowAndHide(_spaces.Focused.Active);
        _slide = default;
    }

    /// <summary>Moves the split next to a tiled window, or the right or bottom edge of a floating one.</summary>
    private void ResizeWindow(ManagedWindow w, Direction direction)
    {
        if (w.Fullscreen) return;
        var (x, y) = Step(w, direction);
        if (!w.Tiled)
        {
            Nudge(w, 0, 0, x, y);
            return;
        }
        var layout = w.Workspace.Layout;
        if (x != 0 ? layout.MoveEdge(w.Hwnd, Direction.Right, x) || layout.MoveEdge(w.Hwnd, Direction.Left, x)
                   : layout.MoveEdge(w.Hwnd, Direction.Down, y) || layout.MoveEdge(w.Hwnd, Direction.Up, y))
            _dirty.Add(w.Workspace);
    }

    private (int X, int Y) Step(ManagedWindow w, Direction direction)
    {
        int step = OutputOf(w.Hwnd) is { } output ? Scaled(KeyboardStep, output) : KeyboardStep;
        return direction switch
        {
            Direction.Left => (-step, 0),
            Direction.Right => (step, 0),
            Direction.Up => (0, -step),
            _ => (0, step),
        };
    }

    private Rect Nudge(ManagedWindow w, int x, int y, int width, int height)
    {
        var from = Window.Frame(w.Hwnd);
        if (IsZoomed(w.Hwnd) || IsFullscreen(w)) return from;
        // Build on the previous destination, so rapid key repeats never lose a step.
        var r = w.Motion?.To ?? from;
        var target = new Rect(r.X + x, r.Y + y, Math.Max(100, r.Width + width), Math.Max(100, r.Height + height));
        UpdateMargins(w);
        if (AnimationFor("windows", w) is { } animation) StartMotion(w, from, target, animation);
        else
        {
            w.Motion = null;
            Request(w, target);
        }
        return target;
    }

    private void ToggleFullscreen(ManagedWindow w)
    {
        if (!w.OnScreen || w.Sticky || OutputOf(w.Hwnd) is not { } output) return;
        w.Fullscreen = !w.Fullscreen;
        w.Corrections = 0;
        if (!w.Fullscreen) Taskbar.MarkFullscreen(w.Hwnd, false); // see TellTaskbar for the opposite
        if (w.Fullscreen)
        {
            PrepareToMove(w);
            SetWindowPos(w.Hwnd, 0, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_ASYNCWINDOWPOS); // above floating windows
        }
        if (w.Tiled) _dirty.Add(w.Workspace);
        else if (w.Fullscreen)
        {
            w.Target = output.Bounds;
            MoveToTarget(w);
        }
        else Restore(w);
        UpdateOpacity(w);
        if (w.Fullscreen || !Restack(w)) UpdateBorder(w);
    }

    private void ChangeLayout(string arg)
    {
        var workspace = Active()?.Workspace ?? _spaces.Focused.Active;
        _spaces.SetLayout(workspace, Enum.TryParse<LayoutType>(arg, ignoreCase: true, out var type) ? type
            : workspace.LayoutType == LayoutType.Dwindle ? LayoutType.Master : LayoutType.Dwindle);
        _dirty.Add(workspace);
    }

    private void ToggleFloating(ManagedWindow w)
    {
        if (w.Sticky) return;
        if (w.Fullscreen) ToggleFullscreen(w);
        w.Floating = !w.Floating;
        if (w.Floating)
        {
            Untile(w);
            Restore(w);
        }
        else if (w.Shown) Tile(w);
        UpdateBorder(w);
    }

    private static void Exec(string command)
    {
        try
        {
            command = Environment.ExpandEnvironmentVariables(command);
            var (file, args) = File.Exists(command) || command.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? (command, "") : Commands.SplitCommandLine(command);
            using var _ = Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            Log.Warn($"Cannot start \"{command}\": {e.Message}");
        }
    }
}
