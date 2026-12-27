namespace HyprWin.Core;

[Flags]
public enum Modifiers { None = 0, Super = 1, Alt = 2, Ctrl = 4, Shift = 8 }

/// <summary>A key chord and what it does: a command, or a Lua function. <paramref name="Key"/> is a Win32 virtual-key code.</summary>
public sealed record Keybind(Modifiers Mods, int Key, string Command, string Arg = "", Action? Callback = null);

/// <summary>Overrides how matching windows are treated. Properties that are null match everything.</summary>
public sealed record WindowRule(WindowKind Kind, string? Process = null, string? Class = null, string? Title = null)
{
    public bool Matches(WindowInfo w) =>
        (Process is null || Process.Equals(w.Process, StringComparison.OrdinalIgnoreCase))
        && (Class is null || Class.Equals(w.Class, StringComparison.OrdinalIgnoreCase))
        && (Title is null || w.Title.Contains(Title, StringComparison.OrdinalIgnoreCase));
}

/// <summary>All settings, with their defaults. <see cref="LuaConfig"/> fills this in from init.lua.</summary>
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

    /// <summary>The last matching rule wins.</summary>
    public IReadOnlyList<WindowRule> WindowRules { get; init; } =
        [new(WindowKind.Float, Process: "CalculatorApp.exe"), new(WindowKind.Float, Process: "Taskmgr.exe")];

    public IReadOnlyList<Keybind> Keybinds { get; init; } = DefaultKeybinds(Modifiers.Super);

    public static List<Keybind> DefaultKeybinds(Modifiers mod)
    {
        const int Return = 0x0D, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
        List<Keybind> binds =
        [
            new(mod, 'Q', "close"),
            new(mod, 'V', "togglefloating"),
            new(mod, Return, "exec", "wt.exe"),
            new(mod | Modifiers.Shift, 'R', "reload"),
        ];
        foreach (var (key, arrow, direction) in new[]
                 { ('H', Left, "left"), ('J', Down, "down"), ('K', Up, "up"), ('L', Right, "right") })
        {
            foreach (int k in new[] { key, arrow })
            {
                binds.Add(new(mod, k, "movefocus", direction));
                binds.Add(new(mod | Modifiers.Shift, k, "movewindow", direction));
            }
        }
        return binds;
    }
}
