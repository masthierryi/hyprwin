namespace HyprWin.Core;

/// <summary>The commands that shortcuts and scripts can run, as "name" plus one argument.</summary>
public static class Commands
{
    private static readonly Dictionary<string, string[]?> Known = new() // allowed arguments, or null for any
    {
        ["close"] = [""],
        ["togglefloating"] = [""],
        ["movefocus"] = Enum.GetNames<Direction>(),
        ["movewindow"] = Enum.GetNames<Direction>(),
        ["resize"] = Enum.GetNames<Direction>(),
        ["fullscreen"] = [""],
        ["layout"] = [.. Enum.GetNames<LayoutType>(), "toggle"],
        ["exec"] = null,
        ["reload"] = [""],
    };

    /// <summary>In the plan but not built yet. A config may already contain them.</summary>
    private static readonly HashSet<string> Planned = ["workspace", "movetoworkspace", "togglespecialworkspace"];

    public static bool IsPlanned(string command) => Planned.Contains(command);

    /// <summary>What is wrong with a command, or null.</summary>
    public static string? Problem(string command, string arg)
    {
        if (!Known.TryGetValue(command, out var allowed))
            return IsPlanned(command) ? $"\"{command}\" is not available yet" : $"there is no command \"{command}\"";
        if (allowed is null)
            return arg.Trim().Length == 0 ? $"\"{command}\" needs an argument" : null;
        if (allowed.Contains(arg, StringComparer.OrdinalIgnoreCase)) return null;
        return allowed is [""] ? $"\"{command}\" takes no argument"
            : $"\"{command}\" needs {string.Join(", ", allowed.Select(a => $"\"{a.ToLowerInvariant()}\""))}, not \"{arg}\"";
    }

    /// <summary>Splits "C:\Program Files\app.exe" -x into the program and its arguments.</summary>
    public static (string File, string Args) SplitCommandLine(string line)
    {
        line = line.Trim();
        int end = line.StartsWith('"') ? line.IndexOf('"', 1) : line.IndexOf(' ');
        if (end < 0) return (line.Trim('"'), "");
        return (line[..end].Trim('"'), line[(end + 1)..].Trim());
    }
}
