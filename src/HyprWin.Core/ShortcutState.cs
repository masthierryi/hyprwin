namespace HyprWin.Core;

/// <summary>Physical key state owned by the input hook thread. Own synthetic keys bypass it.</summary>
public sealed class ShortcutState
{
    private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
    private readonly bool[] _down = new bool[256];
    public HashSet<uint> Swallowed { get; } = [];

    // The manager changes policy. Only the hook thread touches key state. Publish
    // policy and generation together so a queued bind cannot cross either edge.
    private int _generation, _observed;
    public bool Passthrough
    {
        get => (Volatile.Read(ref _generation) & 1) != 0;
        set
        {
            if (value != Passthrough) Interlocked.Increment(ref _generation);
        }
    }

    public void Invalidate() => Interlocked.Add(ref _generation, 2); // retain the policy bit

    public int BeginInput()
    {
        int generation = Volatile.Read(ref _generation);
        if (_observed != generation)
        {
            // A secure desktop can consume releases without delivering any hook events.
            Array.Clear(_down);
            Swallowed.Clear();
            _observed = generation;
        }
        return generation;
    }

    public bool Accepts(int generation) => (generation & 1) == 0 && generation == Volatile.Read(ref _generation);

    public void Key(uint vk, bool up)
    {
        if (vk < 256) _down[vk] = !up;
    }

    // Windows 10 can treat Win plus a swallowed mouse click and VK_UNASSIGNED as
    // a bare Win press. Only tap Ctrl for Win alone, never over another modifier.
    public ushort MouseMenuMask => Pressed == Modifiers.Super ? (ushort)0xA2 : (ushort)0xE8;

    public Modifiers Pressed =>
        (_down[VK_LWIN] || _down[VK_RWIN] ? Modifiers.Super : 0)
        | (_down[VK_MENU] || _down[0xA4] || _down[0xA5] ? Modifiers.Alt : 0)
        | (_down[VK_CONTROL] || _down[0xA2] || _down[0xA3] ? Modifiers.Ctrl : 0)
        | (_down[VK_SHIFT] || _down[0xA0] || _down[0xA1] ? Modifiers.Shift : 0);
}
