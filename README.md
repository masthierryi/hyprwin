# HyprWin

A tiling window manager for Windows 10 and 11, inspired by [Hyprland](https://hypr.land). C# on .NET 10.

**Status: early MVP (milestones 1 and 2 of 7).** It tiles windows and has a fixed keymap. There is no
Lua config, workspaces or animations yet; see the [roadmap](docs/ROADMAP.md).

## Try it

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet run --project src/HyprWin -- --list     # shows how each window would be treated, changes nothing
dotnet run --project src/HyprWin -- --debug    # starts it, with a live log
```

`dotnet publish src/HyprWin -c Release -r win-x64 --self-contained -o artifacts/hyprwin` makes a build that
runs without the SDK.

### Get out

These work even if the normal shortcuts do not:

| Keys | |
|---|---|
| `Ctrl+Alt+Shift+P` | Pause: put all windows back and free all shortcuts. Again to resume. |
| `Ctrl+Alt+Shift+Q` | Quit and put all windows back. |

Ending `hyprwin.exe` in Task Manager is also safe: windows stay where they are, and none are hidden.

### Keys

| Keys | |
|---|---|
| `Win+H/J/K/L` or `Win+arrows` | Move focus |
| `Win+Shift+H/J/K/L` or `Win+Shift+arrows` | Swap the window with its neighbour, or move it to the next monitor |
| `Win+V` | Toggle floating |
| `Win+Q` | Close the window |
| `Win+Enter` | Open Windows Terminal |

Drag a tiled window onto another to swap them, or drag an edge to resize the split.

**`Win+L` locks the PC.** Windows does not let programs block it, so use `Win+Right`. The other shortcuts
above replace their Windows versions (such as clipboard history on `Win+V`) while HyprWin runs.

The log is in `%LOCALAPPDATA%\HyprWin\hyprwin.log`.

## Development

```
dotnet test tests/HyprWin.Tests      # layout and classification logic, runs on any OS
dotnet run --project tests/HyprWin.Smoke -- <path to hyprwin.exe>   # real windows and key presses, Windows only
```

CI runs both on a real Windows desktop. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
