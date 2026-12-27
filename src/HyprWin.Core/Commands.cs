namespace HyprWin.Core;

/// <summary>The commands that shortcuts and scripts can run, as "name" plus one argument.</summary>
public static class Commands
{
    private static readonly Dictionary<string, string[]?> Known = new() // allowed arguments, or null for any
    {
        ["close"] = [""],
        ["togglesplit"] = [""],
        ["togglefloating"] = [""],
        ["movefocus"] = Enum.GetNames<Direction>(),
        ["movewindow"] = Enum.GetNames<Direction>(),
        ["resize"] = Enum.GetNames<Direction>(),
        ["fullscreen"] = [""],
        ["layout"] = [.. Enum.GetNames<LayoutType>(), "toggle"],
        ["togglespecialworkspace"] = [""],
        ["wallpaper"] = null,
        ["exec"] = null,
        ["launcher"] = [""],
        ["reload"] = [""],
        ["quit"] = [""],
    };

    /// <summary>What is wrong with a command, or null.</summary>
    public static string? Problem(string command, string arg)
    {
        if (command is "workspace" or "movetoworkspace" or "movetoworkspacesilent")
            return Workspace.IsName(arg) || arg is "next" or "prev" ? null
                : $"\"{command}\" needs a number from 1 to 99, \"next\", \"prev\" or \"special\", not \"{arg}\"";
        if (!Known.TryGetValue(command, out var allowed)) return $"there is no command \"{command}\"";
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
