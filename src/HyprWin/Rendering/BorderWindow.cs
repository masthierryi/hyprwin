using System.Numerics;
using System.Runtime.InteropServices;
using HyprWin.Core;
using HyprWin.Logging;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using static HyprWin.Win32.Native;

namespace HyprWin.Rendering;

/// <summary>Composition is optional. A failed visual must never block tiling or window recovery.</summary>
internal sealed class BorderWindow(Func<CompositionBorder>? create = null) : IDisposable
{
    private readonly record struct State(nint Above, Rect Frame, int Size, int Radius, float Opacity,
        bool Blur, Gradient Colors, Animation? Change, Animation? Turning);

    private sealed class Visual(Func<CompositionBorder>? factory) : VisualThread.IVisual
    {
        public readonly FrameSlot<State> Slot = new();
        public volatile bool Disposed;
        public volatile nint Hwnd;
        public volatile int Owner;
        private CompositionBorder? _border;

        public bool Draw(long now)
        {
            Owner = Environment.CurrentManagedThreadId;
            try
            {
                if (!Disposed)
                {
                    if (!Slot.Read(out var state)) return true;
                    if (state.Frame.Width <= 0 || state.Frame.Height <= 0) _border?.Hide();
                    else
                    {
                        TraceWrite?.Invoke("Border", state.Above);
                        _border ??= factory?.Invoke() ?? new CompositionBorder();
                        _border.Show(state.Above, state.Frame, state.Size, state.Radius, state.Opacity,
                            state.Blur, state.Colors, state.Change, state.Turning);
                    }
                    Hwnd = _border?.Hwnd ?? 0;
                    return true;
                }
            }
            catch (Exception e) { Log.Warn($"Disabling border: {e.GetBaseException().Message}"); }
            Hwnd = 0;
            _border?.Dispose();
            return false;
        }
    }

    private Visual? _visual;
    private State _last;
    public int OwnerThread => _visual?.Owner ?? 0;
    public nint Hwnd => _visual?.Hwnd ?? 0;

    public void Show(nint above, Rect frame, int size, int radius, float opacity, bool blur, Gradient colors, Animation? change, Animation? turning)
    {
        if (_visual == null) VisualThread.Add(_visual = new Visual(create));
        var next = new State(above, frame, size, radius, opacity, blur, colors, change, turning);
        if (_last == next) return;
        _last = next;
        _visual.Slot.Publish(_last);
    }

    // Only the stack audit knows that another window moved between this border and its owner.
    public void Restack()
    {
        if (_last.Frame.Width > 0) _visual?.Slot.Publish(_last);
    }

    public void Move(Rect frame, float opacity)
    {
        if (_visual == null || _last.Frame.Width <= 0 || (_last.Frame == frame && _last.Opacity == opacity)) return;
        _last = _last with { Frame = frame, Opacity = opacity };
        _visual.Slot.Publish(_last);
    }

    public void Hide()
    {
        if (_last.Frame == default) return;
        _last = default;
        _visual?.Slot.Publish(default);
    }

    public void Dispose()
    {
        if (_visual == null) return;
        _visual.Disposed = true;
        _visual = null;
        _last = default;
        VisualThread.Signal();
    }
}

/// <summary>
/// The coloured frame around a window: a click-through window of ours, kept directly beneath it. It has no bitmap of
/// its own. Windows' compositor draws the shapes on the GPU, and runs the colour animations without our help.
/// </summary>
internal sealed unsafe partial class CompositionBorder : IDisposable
{
    private const string ClassName = "HyprWinBorder";
    private const int Stops = 13; // every gradient is resampled to this, so that any two can blend into each other
    private const int AngleSteps = 36;
    private static readonly WndProc Proc = (hwnd, msg, wParam, lParam) => DefWindowProc(hwnd, msg, wParam, lParam);
    private static readonly Compositor Compositor;
    private static readonly nint DesktopInterop;

    private readonly nint _hwnd;
    private readonly DesktopWindowTarget _target;
    private readonly ContainerVisual _root = Compositor.CreateContainerVisual();
    private readonly ShapeVisual _shapes = Compositor.CreateShapeVisual();
    private readonly CompositionRoundedRectangleGeometry _outline = Compositor.CreateRoundedRectangleGeometry();
    private readonly CompositionSpriteShape _stroke;
    private readonly CompositionLinearGradientBrush _brush = Compositor.CreateLinearGradientBrush();
    private SpriteVisual? _blur;
    private CompositionRoundedRectangleGeometry? _blurClip;
    private bool _visible;
    private (int Width, int Height, int Size, int Radius) _shape;
    private Gradient? _colors;
    private Animation? _turning;

    static CompositionBorder()
    {
        RegisterClass(ClassName, Proc);
        // The compositor needs a dispatcher queue on this thread; our message loop drives it.
        Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(
            new DispatcherQueueOptions { Size = sizeof(DispatcherQueueOptions), ThreadType = 2, ApartmentType = 2 }, out _));
        Compositor = new Compositor();
        var interop = new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"); // ICompositorDesktopInterop
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(((WinRT.IWinRTObject)Compositor).NativeObject.ThisPtr, in interop, out DesktopInterop));
    }

    public CompositionBorder()
    {
        _hwnd = CreateWindowEx(WS_EX_NOREDIRECTIONBITMAP | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            ClassName, "", WS_POPUP, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0);
        if (_hwnd == 0) throw new System.ComponentModel.Win32Exception();
        try
        {
            nint target;
            var create = ((delegate* unmanaged<nint, nint, int, nint*, int>**)DesktopInterop)[0][3]; // CreateDesktopWindowTarget
            Marshal.ThrowExceptionForHR(create(DesktopInterop, _hwnd, 0, &target));
            try { _target = DesktopWindowTarget.FromAbi(target); }
            finally { Marshal.Release(target); }

            for (int i = 0; i < Stops; i++) _brush.ColorStops.Add(Compositor.CreateColorGradientStop(i / (Stops - 1f), default));
            _stroke = Compositor.CreateSpriteShape(_outline);
            _stroke.StrokeBrush = _brush;
            _shapes.Shapes.Add(_stroke);
            _shapes.RelativeSizeAdjustment = _root.RelativeSizeAdjustment = Vector2.One;
            _root.Children.InsertAtTop(_shapes);
            _target.Root = _root;
        }
        catch
        {
            DestroyWindow(_hwnd);
            throw;
        }
    }

    /// <summary>The handle while it is on screen, else 0.</summary>
    public nint Hwnd => _visible ? _hwnd : 0;

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateRectRgn(int left, int top, int right, int bottom);
    [LibraryImport("gdi32.dll")]
    private static partial int CombineRgn(nint result, nint outer, nint inner, int mode);
    [LibraryImport("user32.dll")]
    private static partial int SetWindowRgn(nint hwnd, nint region, int redraw);

    // A preview sits above the clients. Exclude the entire interior from its HWND.
    private bool ClipPreview(int width, int height, int size)
    {
        nint ring = CreateRectRgn(0, 0, width, height);
        nint hole = CreateRectRgn(size, size, width - size, height - size);
        bool applied = ring != 0 && hole != 0 && CombineRgn(ring, ring, hole, 4) != 0
            && SetWindowRgn(_hwnd, ring, 0) != 0; // Windows owns the ring on success
        if (!applied && ring != 0) DeleteObject(ring);
        if (hole != 0) DeleteObject(hole);
        return applied;
    }

    /// <param name="above">The window directly above the border: normally the one being framed.</param>
    /// <param name="radius">Corner radius of the window being framed.</param>
    /// <param name="change">How to blend into new colours. Null to switch at once.</param>
    /// <param name="turning">Turns the gradient. Null to keep it still.</param>
    public void Show(nint above, Rect frame, int size, int radius, float opacity, bool blur, Gradient colors, Animation? change, Animation? turning)
    {
        int width = frame.Width + 2 * size, height = frame.Height + 2 * size;
        if (_shape != (width, height, size, radius))
        {
            if (above == 0 && !ClipPreview(width, height, size)) { Hide(); return; }
            _shape = (width, height, size, radius);
            // One pixel wider, reaching under the window, so that no gap shows at its smoothed corners.
            float thickness = size + 1;
            _stroke.StrokeThickness = thickness;
            _outline.Offset = new Vector2(thickness / 2);
            _outline.Size = new Vector2(width - thickness, height - thickness);
            _outline.CornerRadius = new Vector2(radius == 0 ? 0 : radius + size - thickness / 2);
        }
        SetBlur(blur, size, radius, frame);
        SetColors(colors, change, turning);
        _shapes.IsVisible = size > 0;
        _root.Opacity = opacity;
        SetWindowPos(_hwnd, above, frame.X - size, frame.Y - size, width, height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        _visible = true;
    }

    public void Hide()
    {
        if (_visible) ShowWindow(_hwnd, SW_HIDE);
        _visible = false;
    }

    public void Dispose()
    {
        try { _target.Dispose(); }
        finally { DestroyWindow(_hwnd); }
    }

    private void SetColors(Gradient colors, Animation? change, Animation? turning)
    {
        if (!colors.Equals(_colors))
        {
            for (int i = 0; i < Stops; i++)
            {
                uint rgb = colors.At(i / (Stops - 1.0));
                var color = Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                var stop = _brush.ColorStops[i];
                if (change is null || _colors is null)
                {
                    stop.StopAnimation(nameof(stop.Color));
                    stop.Color = color;
                    continue;
                }
                var blend = Compositor.CreateColorKeyFrameAnimation();
                blend.InsertKeyFrame(1, color, Easing(change.Curve));
                blend.Duration = TimeSpan.FromMilliseconds(change.Duration);
                stop.StartAnimation(nameof(stop.Color), blend);
            }
        }
        if (turning != _turning || colors.Angle != _colors?.Angle)
        {
            Turn(nameof(_brush.StartPoint), colors.Angle + 180, turning);
            Turn(nameof(_brush.EndPoint), colors.Angle, turning);
        }
        (_colors, _turning) = (colors, turning);
    }

    /// <summary>Puts one end of the gradient at an angle on a circle around the middle, and lets it go round if asked.</summary>
    private void Turn(string property, double angle, Animation? turning)
    {
        static Vector2 Point(double degrees) => new(0.5f + (float)Math.Cos(double.DegreesToRadians(degrees)) / 2, 0.5f + (float)Math.Sin(double.DegreesToRadians(degrees)) / 2);
        _brush.StopAnimation(property);
        if (property == nameof(_brush.StartPoint)) _brush.StartPoint = Point(angle);
        else _brush.EndPoint = Point(angle);
        if (turning is null) return;

        var circle = Compositor.CreateVector2KeyFrameAnimation();
        var linear = Compositor.CreateLinearEasingFunction();
        for (int i = 0; i <= AngleSteps; i++)
            circle.InsertKeyFrame((float)i / AngleSteps, Point(angle + 360 * turning.Curve.At((double)i / AngleSteps)), linear);
        circle.Duration = TimeSpan.FromMilliseconds(turning.Duration);
        circle.IterationBehavior = AnimationIterationBehavior.Forever;
        _brush.StartAnimation(property, circle);
    }

    private static CompositionEasingFunction Easing(Curve c) =>
        Compositor.CreateCubicBezierEasingFunction(new Vector2((float)c.X1, (float)c.Y1), new Vector2((float)c.X2, (float)c.Y2));

    // shortcut: Windows shows a solid colour instead of blur without a GPU, in battery saver, or with transparency effects off
    private void SetBlur(bool on, int size, int radius, Rect frame)
    {
        if (on && _blur is null)
        {
            int enable = 1;
            DwmSetWindowAttribute(_hwnd, DWMWA_USE_HOSTBACKDROPBRUSH, enable, sizeof(int)); // needed since Windows 11, unknown before
            _blur = Compositor.CreateSpriteVisual();
            _blur.Brush = Compositor.CreateHostBackdropBrush();
            _blurClip = Compositor.CreateRoundedRectangleGeometry();
            _blur.Clip = Compositor.CreateGeometricClip(_blurClip);
            _root.Children.InsertAtBottom(_blur);
        }
        if (_blur is null) return;
        _blur.IsVisible = on;
        _blur.Offset = new Vector3(size, size, 0);
        _blur.Size = _blurClip!.Size = new Vector2(frame.Width, frame.Height);
        _blurClip.CornerRadius = new Vector2(radius);
    }
}
