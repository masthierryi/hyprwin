# Hyprland behavior on Windows

HyprWin manages real application windows on top of Explorer and DWM. The aim is to keep the gestures,
layout decisions and recovery behavior predictable while ordinary Windows apps continue to own their frames,
menus and rendering. See [controls](CONFIG.md#shortcuts), [scripting](IPC.md) and [limits](ROADMAP.md#known-limits).

## Decisions from upstream history

The review searched 8,557 commit subjects in the history ending at
[264cd9e](https://github.com/hyprwm/Hyprland/commit/264cd9e680cbdf243ba23946e6e56c5574e21d93).
The following changes informed the implementation and the regression tests. The Windows implementation
uses its own C# layout engine and Win32 calls. The review focused on behavior and fixes in these areas.

| Upstream change | Behavior in HyprWin | Test or remaining limit |
|---|---|---|
| [Pseudotiling](https://github.com/hyprwm/Hyprland/commit/3f99dad7f563593d298bcd548002e5b53a886825) and [resizing inside a tile](https://github.com/hyprwm/Hyprland/commit/849d65759546bb453481a4a7b5699c540027a05f) | Center the preferred size inside the allocated slot. A resize changes the preferred size. | Native fixture checks size, center and returning to a normal tile. Apps may enforce larger minimums. |
| [Dwindle groups](https://github.com/hyprwm/Hyprland/commit/b6a93b2f0383fc8f084c7757f0f67b8c0ebeccc7) | One member holds the slot. Tab changes replace its handle in place in any layout. The optional bar shows tabs. | Native tests switch, detach, move, restart and close the active tab from another process. Inactive tabs disappear from Alt+Tab. |
| [Previous workspace](https://github.com/hyprwm/Hyprland/commit/04f0efadc33fd3ac9fb0ed176dbc00dde9906f8e) and [per-monitor history](https://github.com/hyprwm/Hyprland/commit/7f09646ab8b5b6d9f835681d0af5d7a0dc29d8f1) | Each display remembers its last numbered workspace. Focusing the same workspace or showing the scratchpad leaves history intact. | Navigation tests use two outputs and negative coordinates. |
| [Focus history](https://github.com/hyprwm/Hyprland/commit/fb2679d5ef1e35358808b336711ad49cb7359717) | Cycle through visible members in layout order or return to the last focused window. | A native modal dialog can block activation of its owner. |
| [Split preselection](https://github.com/hyprwm/Hyprland/commit/a8541d5f645185f184f1c724386ba5aa38fbd18a) and [empty split guard](https://github.com/hyprwm/Hyprland/commit/3faddf40d08fe00738cfe7b85dc48953c27012bb) | The next newly opened tile uses the requested side. Drops, tab changes and restores do not consume it. An absent split is a no-op. | Layout and navigation tests cover these operations, including a reparented leaf. |
| [Float snapping](https://github.com/hyprwm/Hyprland/commit/4093b993a2c79ce576702641134d745ab97c6b2c) and [self-snap fix](https://github.com/hyprwm/Hyprland/commit/6cf193e1662f6f750e964a3e174ae017246b4d48) | Compare other handles, including windows of the same process. Snap to facing edges and the Windows work area. | Pure geometry tests cover edge selection, disabled snapping and off-screen frames. |
| [Pinned monitor ownership](https://github.com/hyprwm/Hyprland/commit/a40f87e612d5b62cc3654b9f7eec5bb8f3eab089) | A pinned float follows its display's active workspace. Moving it to another display updates the pin. | Single-monitor visibility is tested. Physical monitor removal and mixed DPI still need hardware coverage. |

## Other Windows projects reviewed

These links document the design references. They do not imply that the projects share code, protocols or configuration files.

- [FancyWM](https://github.com/FancyWM/fancywm) and [Hypoland](https://github.com/nayiswftw/hypoland)
  informed the single-slot group model and clickable tab labels. HyprWin keeps the tab list in its existing bar.
- [GlazeWM](https://github.com/glzr-io/glazewm) and [Whim](https://github.com/dalyIsaac/Whim)
  informed monitor navigation and independently selectable layouts on each workspace.
- [komorebi](https://github.com/LGUG2Z/komorebi) informed the recovery command and scriptable state.
  HyprWin uses a local, same-user pipe with a separate connection for event delivery.
- [Astur](https://github.com/Page011/Astur) provided a reference for equal columns, rows, grid and monocle.
  Monocle uses native Z-order, so ordinary task switching remains available.
- [Vypr](https://github.com/Cube-Oakley/Vypr), [IIPikx's HyprWin](https://github.com/IIPikx/hyprwin)
  and [Luis Cavada's HyprWin](https://github.com/LuisCavada305/hyprwin) were useful comparisons for modifier
  drags, scratchpads, monitor behavior and restoring a usable desktop.
- [Logical Lunge](https://github.com/KaanAlper/logical-lunge) explores deeper shell integration.
  This project keeps Explorer, the taskbar, native virtual desktops, secure screens and the system tray in place.

## What to verify on hardware

1. Start on one display with a terminal, a browser and two windows of the same editor. Try center and edge
   drops, change tabs, toggle pseudotiling and resize a float. Check app-owned dialogs and context menus.
2. With two displays at different scales, move a pinned float, exchange the active workspaces and disconnect
   the second display. Check that the title bar remains reachable, then reconnect and inspect `hyprwin msg monitors`.
3. Exercise native virtual desktops, sleep and resume, Remote Desktop and a fullscreen game. Apply
   `passthrough` to a client that needs direct input. Confirm emergency pause and quit still work.
4. On a disposable desktop, test an abrupt exit. Check visibility, the saved placement, opacity and Explorer's
   work area before restarting. Do not terminate a session with unsaved work just to test recovery.

DWM controls compositing. HyprWin cannot draw an application after it destroys its window, guarantee the
redraw speed of another process, or make a cross-monitor workspace transition clip like a compositor.
There is no Wayland server, Hyprland plugin ABI, or native virtual desktop replacement here.
