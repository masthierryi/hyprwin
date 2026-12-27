namespace HyprWin.Core.Layouts;

/// <summary>One or more master windows on the left, the others stacked on the right.</summary>
public sealed class MasterLayout(double ratio, int masterCount) : OrderedLayout
{
    private double _ratio = ratio;
    private int _width = 1, _height = 1;
    // Shares belong to slots, so a swap preserves the split positions.
    private readonly Dictionary<int, double> _lines = [];

    private readonly Dictionary<int, double> _temporary = [];
    private Dictionary<int, double> Lines => HasSuspended ? _temporary : _lines;
    protected override void VisibilityChanged() => _temporary.Clear();
    protected override void SlotsChanged()
    {
        _lines.Clear();
        _temporary.Clear();
    }

    public override LayoutState Capture() =>
        new(LayoutType.Master, Windows.Select(w => (long)w).ToArray(), Ratio: _ratio, Masters: masterCount, Lines: new(_lines));

    internal bool Restore(LayoutState state)
    {
        if (state.Masters != masterCount || !(state.Ratio is >= 0.1 and <= 0.9)) return false;
        _ratio = state.Ratio;
        if (state.Lines is null) return true;
        foreach (var (index, value) in state.Lines)
        {
            if (index <= 0 || index >= state.Order.Length || index == masterCount || !(value is > 0 and < 1)) return false;
            _lines[index] = value;
        }
        var boxes = Arrange(new(0, 0, 100000, 100000));
        return boxes.All(pair => pair.Box.Height > 0);
    }

    public override bool MoveEdge(nint window, Direction edge, int delta)
    {
        var windows = Visible;
        int index = windows.IndexOf(window);
        if (index < 0) return false;
        if (edge is Direction.Up or Direction.Down)
        {
            int first = index < masterCount ? 0 : masterCount;
            int count = (first == 0 ? Math.Min(windows.Count, masterCount) : windows.Count - masterCount);
            int line = index - first + (edge == Direction.Down ? 1 : 0);
            if (line <= 0 || line >= count) return false;
            double min = Math.Min(0.1, 0.5 / count);
            double At(int i) => Line(first, count, i);
            Lines[first + line] = Math.Clamp(At(line) + (double)delta / _height,
                At(line - 1) + min, Math.Max(At(line - 1) + min, At(line + 1) - min));
            return true;
        }
        if (windows.Count <= masterCount || edge != (index < masterCount ? Direction.Right : Direction.Left)) return false;
        _ratio = Math.Clamp(_ratio + (double)delta / _width, 0.1, 0.9);
        return true;
    }

    public override IReadOnlyList<(nint Window, Rect Box)> Arrange(Rect area)
    {
        var windows = Visible;
        _height = Math.Max(1, area.Height);
        _width = Math.Max(1, area.Width);
        if (windows.Count <= masterCount) return Stack(windows, 0, windows.Count, area).ToList();
        int split = (int)Math.Round(area.Width * _ratio);
        return Stack(windows, 0, masterCount, area with { Width = split })
            .Concat(Stack(windows, masterCount, windows.Count - masterCount, area with { X = area.X + split, Width = area.Width - split })).ToList();
    }

    private double Line(int first, int count, int i) => Lines.GetValueOrDefault(first + i, (double)i / count);

    private IEnumerable<(nint, Rect)> Stack(List<nint> windows, int first, int count, Rect box)
    {
        int Y(int i) => (int)Math.Round(box.Height * Line(first, count, i));
        for (int i = 0; i < count; i++)
            yield return (windows[first + i], box with { Y = box.Y + Y(i), Height = Y(i + 1) - Y(i) });
    }
}
