namespace HyprWin.Core.Layouts;

/// <summary>One or more master windows on the left, the others stacked on the right.</summary>
public sealed class MasterLayout(double ratio, int masterCount) : ILayout
{
    private readonly List<nint> _windows = []; // masters first
    private double _ratio = ratio;
    private int _width = 1, _height = 1;
    // Shares belong to slots, so a swap preserves the split positions.
    private readonly Dictionary<int, double> _lines = [];

    public IEnumerable<nint> Windows => _windows;

    /// <summary>New windows join the end of the stack, like Hyprland's new_status = slave.</summary>
    public void Add(nint window, nint near)
    {
        if (_windows.Contains(window)) return;
        _windows.Add(window);
        _lines.Clear();
    }

    public void Remove(nint window)
    {
        if (_windows.Remove(window)) _lines.Clear();
    }

    public void Swap(nint a, nint b)
    {
        int i = _windows.IndexOf(a), j = _windows.IndexOf(b);
        if (i >= 0 && j >= 0) (_windows[i], _windows[j]) = (b, a);
    }

    public bool MoveEdge(nint window, Direction edge, int delta)
    {
        int index = _windows.IndexOf(window);
        if (index < 0) return false;
        if (edge is Direction.Up or Direction.Down)
        {
            int first = index < masterCount ? 0 : masterCount;
            int count = (first == 0 ? Math.Min(_windows.Count, masterCount) : _windows.Count - masterCount);
            int line = index - first + (edge == Direction.Down ? 1 : 0);
            if (line <= 0 || line >= count) return false;
            double min = Math.Min(0.1, 0.5 / count);
            double At(int i) => Line(first, count, i);
            _lines[first + line] = Math.Clamp(At(line) + (double)delta / _height,
                At(line - 1) + min, Math.Max(At(line - 1) + min, At(line + 1) - min));
            return true;
        }
        if (_windows.Count <= masterCount || edge != (index < masterCount ? Direction.Right : Direction.Left)) return false;
        _ratio = Math.Clamp(_ratio + (double)delta / _width, 0.1, 0.9);
        return true;
    }

    public IReadOnlyList<(nint Window, Rect Box)> Arrange(Rect area)
    {
        _height = Math.Max(1, area.Height);
        _width = Math.Max(1, area.Width);
        if (_windows.Count <= masterCount) return Stack(0, _windows.Count, area).ToList();
        int split = (int)Math.Round(area.Width * _ratio);
        return Stack(0, masterCount, area with { Width = split })
            .Concat(Stack(masterCount, _windows.Count - masterCount, area with { X = area.X + split, Width = area.Width - split })).ToList();
    }

    private double Line(int first, int count, int i) => _lines.GetValueOrDefault(first + i, (double)i / count);

    private IEnumerable<(nint, Rect)> Stack(int first, int count, Rect box)
    {
        int Y(int i) => (int)Math.Round(box.Height * Line(first, count, i));
        for (int i = 0; i < count; i++)
            yield return (_windows[first + i], box with { Y = box.Y + Y(i), Height = Y(i + 1) - Y(i) });
    }
}
