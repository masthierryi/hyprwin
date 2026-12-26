namespace HyprWin.Core;

[Flags]
public enum Modifiers { None = 0, Super = 1, Alt = 2, Ctrl = 4, Shift = 8 }

/// <summary>A key chord and the command it runs. <paramref name="Key"/> is a Win32 virtual-key code.</summary>
public sealed record Keybind(Modifiers Mods, int Key, string Command, string Arg = "");

/// <summary>All settings, with their defaults. Milestone 3 fills this in from init.lua.</summary>
public sealed record Config
{
    // Sizes are at 100% scaling; they are multiplied by each monitor's DPI scale.
    public int GapsIn { get; init; } = 5;
    public int GapsOut { get; init; } = 10;
    public int BorderSize { get; init; } = 2;

    /// <summary>Drop gaps and border when a monitor shows a single tiled window.</summary>
    public bool SmartGaps { get; init; }

    // 0xRRGGBB
    public uint ActiveBorder { get; init; } = 0x89b4fa;
    public uint InactiveBorder { get; init; } = 0x45475a;

    public IReadOnlySet<string> FloatProcesses { get; init; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CalculatorApp.exe", "Taskmgr.exe" };

    public IReadOnlyList<Keybind> Keybinds { get; init; } = DefaultKeybinds();

    private static List<Keybind> DefaultKeybinds()
    {
        const int Return = 0x0D, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
        List<Keybind> binds =
        [
            new(Modifiers.Super, 'Q', "close"),
            new(Modifiers.Super, 'V', "togglefloating"),
            new(Modifiers.Super, Return, "exec", "wt.exe"),
        ];
        foreach (var (key, arrow, direction) in new[]
                 { ('H', Left, "left"), ('J', Down, "down"), ('K', Up, "up"), ('L', Right, "right") })
        {
            foreach (int k in new[] { key, arrow })
            {
                binds.Add(new(Modifiers.Super, k, "movefocus", direction));
                binds.Add(new(Modifiers.Super | Modifiers.Shift, k, "movewindow", direction));
            }
        }
        return binds;
    }
}
