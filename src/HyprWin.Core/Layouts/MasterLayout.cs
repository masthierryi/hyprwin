namespace HyprWin.Core.Layouts;

/// <summary>One or more master windows on the left, the others stacked on the right.</summary>
public sealed class MasterLayout(double ratio, int masterCount) : ILayout
{
    private readonly List<nint> _windows = []; // masters first
    private double _ratio = ratio;
    private int _width = 1; // of the area last arranged

    public IEnumerable<nint> Windows => _windows;

    /// <summary>New windows join the end of the stack, like Hyprland's new_status = slave.</summary>
    public void Add(nint window, nint near)
    {
        if (!_windows.Contains(window)) _windows.Add(window);
    }

    public void Remove(nint window) => _windows.Remove(window);

    public void Swap(nint a, nint b)
    {
        int i = _windows.IndexOf(a), j = _windows.IndexOf(b);
        if (i >= 0 && j >= 0) (_windows[i], _windows[j]) = (b, a);
    }

    public bool MoveEdge(nint window, Direction edge, int delta)
    {
        // Only the line between masters and stack can move.
        int index = _windows.IndexOf(window);
        if (index < 0 || _windows.Count <= masterCount || edge != (index < masterCount ? Direction.Right : Direction.Left)) return false;
        _ratio = Math.Clamp(_ratio + (double)delta / _width, 0.1, 0.9);
        return true;
    }

    public IReadOnlyList<(nint Window, Rect Box)> Arrange(Rect area)
    {
        _width = Math.Max(1, area.Width);
        if (_windows.Count <= masterCount) return Stack(_windows, area).ToList();
        int split = (int)Math.Round(area.Width * _ratio);
        return Stack(_windows[..masterCount], area with { Width = split })
            .Concat(Stack(_windows[masterCount..], area with { X = area.X + split, Width = area.Width - split })).ToList();
    }

    private static IEnumerable<(nint, Rect)> Stack(List<nint> windows, Rect box)
    {
        int Line(int i) => box.Height * i / windows.Count;
        return windows.Select((w, i) => (w, box with { Y = box.Y + Line(i), Height = Line(i + 1) - Line(i) }));
    }
}
