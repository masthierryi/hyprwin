HyprWin is a tiling window manager for Windows 10 and 11, inspired by Hyprland.

**New in 0.7.1:** windows that grow during an animation no longer show leftovers of their old content.

**Install:** download `HyprWin-Setup-0.7.1.exe` below and run it. It needs no administrator rights and includes .NET.
The program is not signed, so Windows SmartScreen may warn about it: "More info", then "Run anyway".

**Get out at any time:** `Ctrl+Alt+Shift+P` pauses it and `Ctrl+Alt+Shift+Q` quits it. Both put your windows back.

## What it does

- Tiles windows automatically, with dwindle and master layouts, floating and fullscreen windows
- Ten workspaces and a scratchpad, shared between monitors as in Hyprland
- Configured in Lua, applied as soon as you save the file
- Animations, gradient borders, opacity
- Status bar with your own widgets, app launcher, control from scripts

The [README](https://github.com/wcif/hyprwin#keys) lists the keys, and [CONFIG.md](https://github.com/wcif/hyprwin/blob/v0.7.1/docs/CONFIG.md) every setting.

## Early version

It is tested automatically on one monitor on Windows Server 2025, which has the same base as Windows 11 24H2. Not
tested yet: several monitors with real windows, Windows 10, games, and running next to programs started as
administrator. Blur is experimental. `Win+L` always locks the PC, because Windows does not let programs change that.
