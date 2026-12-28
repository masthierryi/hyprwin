using HyprWin.Core;
using HyprWin.Core.Layouts;
using HyprWin.Rendering;
using HyprWin.Input;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

internal sealed partial class WindowManager
{
    private sealed record Gesture(ManagedWindow Window, PointerDrag Drag, bool Resize, int Minimum);
    private Gesture? _gesture;
    private readonly List<Rect> _neighbors = [];

    internal void OnPointer(InputHook.PointerEvent e)
    {
        if (!Running) return;
        if (e.Message == WM_CANCELMODE)
        {
            EndGesture();
            Finish();
            return;
        }
        if (e.Message == WM_MBUTTONDOWN)
        {
            Execute("togglegroup", "", e.Hwnd);
            return;
        }
        if (e.Message is WM_LBUTTONUP or WM_RBUTTONUP)
        {
            TrackGesture(e.At);
            EndGesture(e.At);
            Finish();
            return;
        }
        if (_dragged != 0) return;
        if (e.Message == WM_MOUSEWHEEL && e.Hwnd == 0)
        {
            if (_outputs.GetValueOrDefault(MonitorFromPoint(e.At, MONITOR_DEFAULTTONEAREST)) is { } desktop)
                ScrollWorkspace(desktop, e.Steps);
            return;
        }
        if (_windows.GetValueOrDefault(e.Hwnd) is not { OnScreen: true, Sticky: false, Fullscreen: false } w
            || !IsWindowEnabled(w.Hwnd) || IsZoomed(w.Hwnd) || IsFullscreen(w) || w.Workspace.Output is not { } output) return;

        EndGesture();
        _spaces.Focused = output;
        if (e.Message == WM_MOUSEWHEEL)
        {
            ScrollWorkspace(output, e.Steps);
            return;
        }

        if (GetForegroundWindow() != w.Hwnd) Focus(w);
        var drag = new PointerDrag(Window.Frame(w.Hwnd), e.At.X, e.At.Y, Scaled(_config.DragThreshold, output));
        _gesture = new(w, drag, e.Message == WM_RBUTTONDOWN, Scaled(100, output));
        StartFrames();
    }

    private void ScrollWorkspace(Output output, int steps)
    {
        _spaces.Focused = output;
        var next = _spaces.FindRelative(steps);
        if (next != output.Active) SwitchTo(next);
        Finish();
    }

    internal void TrackGesture(POINT cursor)
    {
        if (_gesture is not { } gesture) return;
        var (w, drag, resize, minimum) = gesture;
        if (!w.OnScreen || !Window.IsShown(w.Hwnd) || IsZoomed(w.Hwnd) || _dragged != 0)
        {
            EndGesture();
            return;
        }
        bool first = !drag.Started;
        if (!drag.Advance(cursor.X, cursor.Y, out int dx, out int dy)) return;
        if (first)
        {
            w.Motion = null;
            UpdateMargins(w);
        }
        if (resize && w.Tiled)
        {
            if (w.PseudoSize is not null)
            {
                w.PseudoSize = drag.Position(true, minimum);
                _dirty.Add(w.Workspace);
            }
            else if (drag.Resize(w.Workspace.Layout, w.Hwnd, dx, dy)) _dirty.Add(w.Workspace);
        }
        else
        {
            if (w.Tiled && _config.DropPreview) ShowDropPreview(w, cursor);
            var frame = drag.Position(resize, minimum);
            if (!resize && !w.Tiled && _config.SnapDistance > 0 && OutputAt(frame) is { } output)
            {
                _neighbors.Clear();
                foreach (var o in _windows.Values)
                    if (o != w && o.OnScreen && !o.Sticky && !o.Fullscreen && o.Workspace.Output == output) _neighbors.Add(o.Place);
                frame = Geometry.Snap(frame, output.WorkArea, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_neighbors), Scaled(_config.SnapDistance, output),
                    2 * Scaled(_config.GapsIn, output));
            }
            if (!resize || !CoverResize(w, frame)) Request(w, frame);
        }
    }

    private readonly BorderWindow _preview = new();
    private (ManagedWindow Over, Direction? Side)? _previewDrop;

    private Direction? DropSide(ManagedWindow over, POINT cursor) =>
        _config.DragSplit && over.Workspace.Layout is DwindleLayout ? Geometry.DropSide(over.Target, cursor.X, cursor.Y) : null;

    private void ShowDropPreview(ManagedWindow w, POINT cursor)
    {
        var space = w.Workspace;
        ManagedWindow? over = null;
        foreach (var o in _windows.Values)
            if (o != w && o.Tiled && o.OnScreen && o.Workspace == space && o.Target.Contains(cursor.X, cursor.Y))
            {
                over = o;
                break;
            }
        if (over is null)
        {
            _preview.Hide();
            _previewDrop = null;
            return;
        }
        var side = DropSide(over, cursor);
        if (_previewDrop == (over, side)) return;
        _previewDrop = (over, side);
        _preview.Hide();

        // Recompute only when crossing targets or zones. A copy keeps the live split ratios untouched.
        if (space.Layout.Capture().Restore(_config, space.Layout.Windows) is not { } copy) return;
        foreach (var suspended in space.Suspended) copy.Suspend(suspended, true);
        if (copy is DwindleLayout tree && side is { } edge) tree.MoveBeside(w.Hwnd, over.Hwnd, edge);
        else copy.Swap(w.Hwnd, over.Hwnd);
        var destination = Frames(space, copy).FirstOrDefault(pair => pair.Window == w).Frame;
        _preview.Show(0, destination, Scaled(3, space.Output!), CornerRadius, 0.9f, false, _config.ActiveBorder, null, null);
    }

    private bool CoverResize(ManagedWindow w, Rect target)
    {
        if (_config.AnimationBackend != AnimationBackend.Ghost || w.Layer != LayerState.Ready || w.Workspace.Output is not { } screen || AnimationFor("windows", w) == null) return false;
        var ghost = w.ResizeCover ??= new Ghost(w.Hwnd, w.Pid, screen.Bounds);
        w.ResizeTarget = target;
        ghost.Publish(target, Byte(w.Alpha));
        if (ghost.Ready) ghost.Hide(Byte(w.Alpha));
        return !ghost.Failed;
    }

    private void ClearResize(ManagedWindow w)
    {
        if (w.ResizeCover == null) return;
        w.ResizeCover.Dispose();
        w.ResizeCover = null;
        if (!w.StillExists || !w.OnScreen) return;
        if (w.Tiled) _dirty.Add(w.Workspace);
        else Request(w, w.ResizeTarget);
    }

    private void CancelGesture()
    {
        if (_gesture?.Resize == true)
            foreach (var w in _windows.Values) ClearResize(w);
        _gesture = null;
        _previewDrop = null;
        _preview.Hide();
    }

    private void EndGesture(POINT? drop = null)
    {
        if (_gesture is not { } gesture) return;
        CancelGesture();
        var (w, drag, resize, minimum) = gesture;
        if (!drag.Started || !w.OnScreen) return;
        if (w.Tiled)
        {
            if (!resize && drop is { } cursor) Drop(w, cursor);
            _dirty.Add(w.Workspace);
        }
        else AdoptOutput(w, drag.Position(resize, minimum));
    }
}
