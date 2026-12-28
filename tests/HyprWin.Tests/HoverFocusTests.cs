using HyprWin.Core;

namespace HyprWin.Tests;

public class HoverFocusTests
{
    [Fact]
    public void Swap_under_pointer_is_not_an_entry_into_the_replacement_tile()
    {
        var hover = new HoverFocus();
        Assert.True(hover.Entered(1, 100, 100));
        hover.Swap(new Rect(0, 0, 500, 400), 2, 100, 100);
        Assert.False(hover.Entered(1, 101, 100)); // still moving
        Assert.False(hover.Entered(2, 102, 100)); // landed under the pointer
        Assert.True(hover.Entered(1, 510, 100));
        Assert.True(hover.Entered(2, 490, 100)); // real crossing back
    }

    [Fact]
    public void Swap_elsewhere_does_not_block_the_next_hover()
    {
        var hover = new HoverFocus();
        hover.Swap(new Rect(0, 0, 500, 400), 2, 600, 100);
        Assert.True(hover.Entered(2, 490, 100));
    }
}
