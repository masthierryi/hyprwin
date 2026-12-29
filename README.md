# HyprWin

A tiling window manager for Windows 10 and 11, inspired by [Hyprland](https://hypr.land). C# on .NET 10.

## Start HyprWin

From the repository root, run the [launcher](artifacts/task3-review.ps1) with PowerShell 7.2 or later.

```powershell
pwsh -NoProfile -File .\artifacts\task3-review.ps1
```

Use this exact command for shortcuts too, with the repository root as the working directory.
The launcher uses the existing Release build in `src/HyprWin/bin/Release/net10.0-windows10.0.17763.0`
and sets `DOTNET_ROOT` to `artifacts/dotnet`. It does not rebuild or publish the app.
On a fresh checkout, put the Windows x64 .NET 10 SDK in `artifacts/dotnet` and build once with
`.\artifacts\dotnet\dotnet.exe build HyprWin.slnx -c Release`.

Quit any running HyprWin or GlazeWM first. Leave PowerShell open. Each session traces the first
five minutes to `artifacts/task3-review/idle-*.log` and ends automatically within **15 minutes**.
Press **Ctrl+Alt+Shift+Q** to quit early or **Ctrl+Alt+Shift+P** to pause or resume.

## Overview

![Three tiled windows with gaps, a gradient border around the active one, and a status bar on top](docs/images/tiled.png)

Tiling, floating, fullscreen, two layouts, workspaces with a scratchpad, animations, gradient borders, opacity, a
status bar, an app launcher, control from scripts, and a Lua config that reloads when saved. All planned milestones
are built; what is untested or missing is in the [roadmap](docs/ROADMAP.md).

Windows glide to their place when you swap them, change the layout or switch workspaces:

![Animation: two windows swap places, the layout changes, and one workspace fades into another](docs/images/animations.gif)

`Win+R` opens the launcher:

![The launcher with "vis" typed in, listing Visual Studio and other matching apps](docs/images/launcher.png)

### Get out

The icon next to the clock has a menu to pause and quit. These work even if the normal shortcuts do not:

| Keys | |
|---|---|
| `Ctrl+Alt+Shift+P` | Pause: put all windows back and free all shortcuts. Again to resume. |
| `Ctrl+Alt+Shift+Q` | Quit and put all windows back. |

A second `hyprwin.exe` waits for the manager to exit. After an unexpected exit it attempts to recover
hidden windows, opacity and saved positions. If both processes were stopped, run `hyprwin.exe --restore`
to recover without starting a manager, or start HyprWin again. Prefer the normal quit shortcut.

### Keys

| Keys | |
|---|---|
| `Win+left drag` | Move a float or preview a tile drop. Aim at the center to swap, at an edge to split in Dwindle |
| `Win+right drag` | Resize from the nearest corner or adjust neighboring splits |
| `Win+middle click` or `Win+Alt+G` | Group a tile with the next one or detach the selected tab |
| `Win+Alt+,` and `Win+Alt+.` | Previous and next tab |
| `Win+,` and `Win+.` | Cycle through visible windows |
| `Win+Backspace` | Previous workspace on this monitor |
| `Win+wheel` | Previous or next workspace, including from the desktop |
| `Win+H/J/K` or `Win+arrows` | Move focus. Use `Win+Right` for right |
| `Win+Shift+H/J/K/L` or arrows | Swap the window with its neighbour, or move it to the next monitor. Moves a floating window |
| `Win+Alt+H/J/K/L` or arrows | Resize |
| `Win+1` ... `Win+9`, `Win+0` | Go to workspace 1 to 10 |
| `Win+Shift+1` ... `Win+Shift+0` | Move the window to a workspace |
| `Win+S`, `Win+Alt+S` | Show or hide the scratchpad, move the window there |
| `Win+V` | Toggle floating |
| `Win+Alt+P` | Pin a float to this monitor across workspace changes |
| `Win+Alt+C` | Center a float in the work area |
| `Win+Alt+V` | Keep the window at its preferred size inside a tile |
| `Win+Alt+T` | Exchange the two sides of a Dwindle split |
| `Win+F` | Toggle fullscreen |
| `Win+T` | Switch between the dwindle and master layouts |
| `Win+Shift+T` | Rotate the nearest Dwindle split |
| `Win+Q` | Close the window |
| `Win+Enter` | Open Windows Terminal |
| `Win+R` | App launcher, instead of the Run dialog |
| `Win+Shift+R` | Reload the config |

The focus follows the mouse by default. The six layouts are Dwindle, master, grid, columns, rows and monocle.

### Configure

The launcher generates `artifacts/task3-review/review.lua` from [src/HyprWin.Core/init.lua](src/HyprWin.Core/init.lua)
on every start. It enables ghost animations, critical damping for moves and opens, sliding workspaces
and `bypass_size_limits`. Edits to the generated file apply to this session only.
See [configuration](docs/CONFIG.md) and [script commands](docs/IPC.md).

**Administrator windows and UAC.** HyprWin skips higher-integrity windows and logs the
process once. Windows can withhold keyboard and mouse shortcuts from a normal process
while an administrator window has focus. Return to a regular window to resume control.
The secure desktop belongs to Windows.

**`Win+L` locks the PC.** Windows does not let programs block it, so use `Win+Right`. The other shortcuts
above replace their Windows versions (such as clipboard history on `Win+V`) while HyprWin runs.

Append `-ValidateOnly` to the launch command to check the generated settings and shutdown request
without starting a manager. The log is in `%LOCALAPPDATA%\HyprWin\hyprwin.log`.

## Development

With the [.NET 10 SDK](https://dotnet.microsoft.com/download):

```
dotnet run --project src/HyprWin -- --list     # shows how each window would be treated, changes nothing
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
pwsh -File installer/portable.ps1    # optional portable ZIP and SHA-256 from the same publish
```

CI runs the tests on a real Windows desktop, and also installs, updates and uninstalls the setup program there. To
publish a release, raise the version in `src/HyprWin/HyprWin.csproj`, update `docs/RELEASE_NOTES.md`, push, and start
the [CI workflow](https://github.com/wcif/hyprwin/actions/workflows/ci.yml) by hand with "Publish this version as a
release" ticked. It publishes once all tests pass. See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).
