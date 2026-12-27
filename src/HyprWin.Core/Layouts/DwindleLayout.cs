namespace HyprWin.Core.Layouts;

/// <summary>
/// Hyprland's dwindle: a binary tree where each new window splits the focused one in two.
/// A split runs across the longer side of its box, so directions alternate by themselves
/// and adapt when the box changes shape, unless <paramref name="preserveSplit"/> is set.
/// </summary>
public sealed class DwindleLayout(SplitDirection direction = SplitDirection.Auto, bool preserveSplit = false) : ILayout
{
    private const double MinRatio = 0.1, MaxRatio = 0.9;

    private sealed class Node
    {
        public Node? Parent, First, Second;
        public nint Window;
        public double Ratio = 0.5;
        public Rect Box;
        public bool SideBySide, Placed, Manual;
    }

    private readonly Dictionary<nint, Node> _leaves = [];
    private Node? _root;

    public IEnumerable<nint> Windows => Leaves(_root).Select(n => n.Window);

    public void Add(nint window, nint near)
    {
        if (_leaves.ContainsKey(window)) return;
        var leaf = _leaves[window] = new Node { Window = window };
        if (_root is null)
        {
            _root = leaf;
            return;
        }

        var target = _leaves.TryGetValue(near, out var n) && n != leaf ? n : Leaves(_root).Last();
        var split = new Node { First = target, Second = leaf };
        Replace(target, split);
        target.Parent = leaf.Parent = split;
    }

    public void Remove(nint window)
    {
        if (!_leaves.Remove(window, out var leaf)) return;
        if (leaf.Parent is not { } split)
        {
            _root = null;
            return;
        }
        Replace(split, split.First == leaf ? split.Second! : split.First!);
    }

    public void Swap(nint a, nint b)
    {
        if (!_leaves.TryGetValue(a, out var na) || !_leaves.TryGetValue(b, out var nb)) return;
        (na.Window, nb.Window) = (b, a);
        (_leaves[a], _leaves[b]) = (nb, na);
    }

    /// <summary>Rotate just this pair and keep its direction until the split is removed.</summary>
    public bool ToggleSplit(nint window)
    {
        if (!_leaves.TryGetValue(window, out var node) || node.Parent is not { Placed: true } split) return false;
        split.Manual = true;
        split.SideBySide = !split.SideBySide;
        return true;
    }

    public bool MoveEdge(nint window, Direction edge, int delta)
    {
        if (!_leaves.TryGetValue(window, out var node)) return false;
        bool horizontal = edge is Direction.Left or Direction.Right;
        bool windowIsFirst = edge is Direction.Right or Direction.Down;

        // The edge belongs to the nearest split along that axis that has the window on the matching side.
        for (; node.Parent is { } split; node = split)
        {
            if (split.SideBySide != horizontal || (split.First == node) != windowIsFirst) continue;
            int extent = Math.Max(1, horizontal ? split.Box.Width : split.Box.Height);
            split.Ratio = Math.Clamp(split.Ratio + (double)delta / extent, MinRatio, MaxRatio);
            return true;
        }
        return false;
    }

    public IReadOnlyList<(nint Window, Rect Box)> Arrange(Rect area)
    {
        if (_root is null) return [];
        Place(_root, area);
        return Leaves(_root).Select(n => (n.Window, n.Box)).ToList();
    }

    private void Place(Node node, Rect box)
    {
        node.Box = box;
        if (node.First is null) return;
        if (!node.Manual && (!node.Placed || !preserveSplit))
            node.SideBySide = direction == SplitDirection.Auto ? box.Width >= box.Height : direction == SplitDirection.Right;
        node.Placed = true;
        if (node.SideBySide)
        {
            int first = (int)Math.Round(box.Width * node.Ratio);
            Place(node.First, box with { Width = first });
            Place(node.Second!, box with { X = box.X + first, Width = box.Width - first });
        }
        else
        {
            int first = (int)Math.Round(box.Height * node.Ratio);
            Place(node.First, box with { Height = first });
            Place(node.Second!, box with { Y = box.Y + first, Height = box.Height - first });
        }
    }

    private void Replace(Node old, Node replacement)
    {
        replacement.Parent = old.Parent;
        if (old.Parent is not { } parent) _root = replacement;
        else if (parent.First == old) parent.First = replacement;
        else parent.Second = replacement;
    }

    private static IEnumerable<Node> Leaves(Node? node) =>
        node is null ? []
        : node.First is null ? [node]
        : Leaves(node.First).Concat(Leaves(node.Second));
}
