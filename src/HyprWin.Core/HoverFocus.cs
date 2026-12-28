namespace HyprWin.Core;

/// <summary>Distinguish a mouse crossing from a tile arriving under the pointer.</summary>
public struct HoverFocus
{
    private nint _hovered, _replacement;
    private Rect _origin;

    public void Swap(Rect origin, nint replacement, int x, int y)
    {
        _origin = origin;
        _replacement = origin.Contains(x, y) ? replacement : 0;
    }

    public void CancelSwap() => _replacement = 0;

    public bool Entered(nint hwnd, int x, int y)
    {
        if (_replacement != 0 && !_origin.Contains(x, y)) CancelSwap();
        if (hwnd == _hovered) return false;
        _hovered = hwnd;
        return hwnd != _replacement;
    }
}
