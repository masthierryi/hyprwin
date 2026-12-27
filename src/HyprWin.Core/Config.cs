using HyprWin.Core.Layouts;

namespace HyprWin.Core;

[Flags]
public enum Modifiers { None = 0, Super = 1, Alt = 2, Ctrl = 4, Shift = 8 }

public enum LayoutType { Dwindle, Master }

/// <summary>Where dwindle puts a new window. Auto: across the longer side.</summary>
public enum SplitDirection { Auto, Right, Down }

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

    public LayoutType Layout { get; init; } = LayoutType.Dwindle;
    public SplitDirection SplitDirection { get; init; }
    public bool PreserveSplit { get; init; }
    public double MasterRatio { get; init; } = 0.55;
    public int MasterCount { get; init; } = 1;

    public bool FocusFollowsMouse { get; init; } = true;

    /// <summary>Move the mouse along when the focus is moved with the keyboard.</summary>
    public bool CursorWarping { get; init; }

    // 0xRRGGBB
    public uint ActiveBorder { get; init; } = 0x89b4fa;
    public uint InactiveBorder { get; init; } = 0x45475a;

    /// <summary>The last matching rule wins.</summary>
    public IReadOnlyList<WindowRule> WindowRules { get; init; } =
        [new(WindowKind.Float, Process: "CalculatorApp.exe"), new(WindowKind.Float, Process: "Taskmgr.exe")];

    public IReadOnlyList<Keybind> Keybinds { get; init; } = DefaultKeybinds(Modifiers.Super);

    public ILayout CreateLayout(LayoutType kind) => kind switch
    {
        LayoutType.Master => new MasterLayout(MasterRatio, MasterCount),
        _ => new DwindleLayout(SplitDirection, PreserveSplit),
    };

    public static List<Keybind> DefaultKeybinds(Modifiers mod)
    {
        const int Return = 0x0D, Left = 0x25, Up = 0x26, Right = 0x27, Down = 0x28;
        var resize = mod | (mod.HasFlag(Modifiers.Alt) ? Modifiers.Ctrl : Modifiers.Alt);
        List<Keybind> binds =
        [
            new(mod, 'Q', "close"),
            new(mod, 'V', "togglefloating"),
            new(mod, 'F', "fullscreen"),
            new(mod, 'T', "layout", "toggle"),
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
                binds.Add(new(resize, k, "resize", direction));
            }
        }
        return binds;
    }
}
