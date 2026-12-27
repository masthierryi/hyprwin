# HyprWin

A tiling window manager for Windows 10 and 11, inspired by [Hyprland](https://hypr.land). C# on .NET 10.

Tiling, floating, fullscreen, two layouts, workspaces with a scratchpad, animations, gradient borders, opacity, a
status bar, an app launcher, control from scripts, and a Lua config that reloads when saved.
See [Windows integration](docs/CONFIG.md#windows-integration) for a setup that preserves native shortcuts
and the [roadmap](docs/ROADMAP.md) for known limits.

## Install

Needs 64-bit Windows 10 version 1809 or later. Nothing else: .NET is included.

1. Open the latest green run on the [Actions page](https://github.com/wcif/hyprwin/actions) (sign in to GitHub), and
   download **HyprWin-Setup** at the bottom.
2. Unpack it and run `HyprWin-Setup-<version>.exe`. It installs for your user only, without administrator rights.

The program is not signed, so Windows SmartScreen may warn about it: "More info", then "Run anyway".

To update, run a newer setup. It closes HyprWin first and puts your windows back. Uninstall it like any other
program. Your settings in `.config\hyprwin` are kept.

### Get out

The icon next to the clock has a menu to pause and quit. These work even if the normal shortcuts do not:

| Keys | |
|---|---|
| `Ctrl+Alt+Shift+P` | Pause: put all windows back and free all shortcuts. Again to resume. |
| `Ctrl+Alt+Shift+Q` | Quit and put all windows back. |

Ending `hyprwin.exe` in Task Manager is also safe. There are two of them: the second one only waits, and brings back
the windows of hidden workspaces when the first one is gone. If both were ended, start HyprWin again to get them back.

### Keys

| Keys | |
|---|---|
| `Win+left drag` | Grab anywhere inside a window. Drop on another tile to swap, or move a floating window freely |
| `Win+right drag` | Resize from the nearest corner or adjust neighboring splits |
| `Win+wheel` | Previous or next workspace, including from the desktop |
| `Win+H/J/K` or `Win+arrows` | Move focus. Use `Win+Right` for right |
| `Win+Shift+H/J/K/L` or arrows | Swap the window with its neighbour, or move it to the next monitor. Moves a floating window |
| `Win+Alt+H/J/K/L` or arrows | Resize |
| `Win+1` ... `Win+9`, `Win+0` | Go to workspace 1 to 10 |
| `Win+Shift+1` ... `Win+Shift+0` | Move the window to a workspace |
| `Win+S`, `Win+Alt+S` | Show or hide the scratchpad, move the window there |
| `Win+V` | Toggle floating |
| `Win+F` | Toggle fullscreen |
| `Win+T` | Switch between the dwindle and master layouts |
| `Win+Shift+T` | Rotate the nearest Dwindle split |
| `Win+Q` | Close the window |
| `Win+Enter` | Open Windows Terminal |
| `Win+R` | App launcher, instead of the Run dialog |
| `Win+Shift+R` | Reload the config |

The focus follows the mouse. Drag a tiled window onto another to swap them, or drag an edge to resize the split.

### Configure

Edit `%USERPROFILE%\.config\hyprwin\init.lua`, which is created on the first start. Everything it can do is in
[docs/CONFIG.md](docs/CONFIG.md). For a status bar, add `bar = {}`. Scripts can control HyprWin with
[`hyprwin msg`](docs/IPC.md).

**`Win+L` locks the PC.** Windows does not let programs block it, so use `Win+Right`. The other shortcuts
above replace their Windows versions (such as clipboard history on `Win+V`) while HyprWin runs.

The log is in `%LOCALAPPDATA%\HyprWin\hyprwin.log`.

## Development

With the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```
dotnet run --project src/HyprWin -- --list     # shows how each window would be treated, changes nothing
dotnet run --project src/HyprWin -- --debug    # starts it, with a live log
dotnet test tests/HyprWin.Tests      # layout and classification logic, runs on any OS
dotnet run --project tests/HyprWin.DesktopTests -c Release   # real windows, private Windows desktop
```

The full interactive suite sends global input. Use a disposable, unlocked desktop with one monitor at 100%
scaling and no running HyprWin instance. CI runs it with animations enabled and disabled.

```powershell
dotnet run --project tests/HyprWin.Smoke -c Release -- <path-to-hyprwin.exe> animations --interactive
```

The setup program is built with [NSIS](https://nsis.sourceforge.io), on Windows or Linux:

```
dotnet publish src/HyprWin -c Release -r win-x64 --self-contained -o artifacts/hyprwin
makensis installer/hyprwin.nsi
```

CI runs the tests on a real Windows desktop, and also installs, updates and uninstalls the setup program there. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
