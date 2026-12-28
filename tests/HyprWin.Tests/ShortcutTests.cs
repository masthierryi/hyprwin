using HyprWin.Core;

namespace HyprWin.Tests;

public class ShortcutTests
{
    [Theory]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    public void Consumed_Win_gesture_masks_Start_with_an_assigned_key_before_either_release(int win)
    {
        var state = new ShortcutState();
        state.Key((uint)win, up: false);
        Assert.Equal(Modifiers.Super, state.Pressed);
        // The hook posts the mask on button down, while Win is still physically down.
        Assert.Equal(0xA2, state.MouseMenuMask); // VK_LCONTROL, never an unassigned VK or Win itself
        state.Key((uint)win, up: true);
        Assert.Equal(Modifiers.None, state.Pressed);
    }

    [Fact]
    public void Mask_does_not_release_a_held_Ctrl()
    {
        var state = new ShortcutState();
        state.Key(0x5B, up: false);
        state.Key(0xA2, up: false);
        Assert.NotEqual(0xA2, state.MouseMenuMask);
    }
}
