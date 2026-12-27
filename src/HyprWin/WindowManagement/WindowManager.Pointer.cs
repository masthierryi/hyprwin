using HyprWin.Core;
using HyprWin.Input;
using HyprWin.Win32;
using static HyprWin.Win32.Native;

namespace HyprWin.WindowManagement;

internal sealed partial class WindowManager
{
    private sealed record Gesture(ManagedWindow Window, PointerDrag Drag, bool Resize, int Minimum);
    private Gesture? _gesture;

    internal void OnPointer(InputHook.PointerEvent e)
    {
        if (!Running) return;
        if (e.Message == WM_CANCELMODE)
        {
            EndGesture();
            Finish();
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

    private void TrackGesture(POINT cursor)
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
            var frame = drag.Position(resize, minimum);
            if (!resize && !w.Tiled && _config.SnapDistance > 0 && OutputAt(frame) is { } output)
            {
                var neighbors = _windows.Values.Where(o => o != w && o.OnScreen && !o.Sticky && !o.Fullscreen
                    && o.Workspace.Output == output).Select(o => o.Place);
                frame = Geometry.Snap(frame, output.WorkArea, neighbors, Scaled(_config.SnapDistance, output),
                    2 * Scaled(_config.GapsIn, output));
            }
            Request(w, frame);
        }
    }

    private void EndGesture(POINT? drop = null)
    {
        if (_gesture is not { } gesture) return;
        _gesture = null;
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
