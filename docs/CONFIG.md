# Configuration

HyprWin reads `%USERPROFILE%\.config\hyprwin\init.lua` and creates it on the first start. It is a normal
[Lua 5.4](https://www.lua.org/manual/5.4/) program. Saving it applies the changes immediately.

If it has an error, a red banner shows what and where, and the previous settings stay active. Misspelled
settings and commands are skipped with a warning. `print()` writes to the log.

## Settings

```lua
config = {
    gaps_in = 5,
    active_border = "#89b4fa",
}
```

| Setting | Default | |
|---|---|---|
| `modkey` | `"SUPER"` | Key used by the built-in shortcuts below: `SUPER`, `ALT`, `CTRL`, `SHIFT` |
| `default_binds` | `true` | Set to `false` for only explicit keyboard binds and emergency shortcuts |
| `mouse_binds` | `true` | Modifier + left/right drag anywhere in a managed window |
| `mouse_wheel_workspaces` | `true` | Modifier + wheel changes workspace over a managed window or the desktop |
| `drag_threshold` | `4` | Movement in pixels before a modifier drag starts |
| `gaps_in`, `gaps_out` | `5`, `10` | Space around each window, and at the screen edge |
| `smart_gaps` | `false` | No gaps or border when a monitor has only one tiled window |
| `border_size` | `2` | `0` turns borders off |
| `active_border`, `inactive_border` | `"#89b4fa"`, `"#45475a"` | A colour, or a gradient of up to ten: `{ "#89b4fa", "#cba6f7", angle = 45 }` |
| `rounding` | not set | Windows 11 only has three corner sizes: `0` is square, `1` to `5` small (4 pixels), more is normal (8 pixels) |
| `active_opacity`, `inactive_opacity` | `1.0` | `0.1` to `1.0` |
| `blur` | `false` | Blur what is behind translucent windows. Experimental, see below |
| `animations` | not set | `true` or `false`. If not set, the "Animation effects" switch in the Windows settings decides |
| `animation_speed` | `1.0` | `2.0` is twice as fast |
| `layout` | `"dwindle"` | Or `"master"` |
| `workspaces` | `10` | How many have shortcuts and take part in `next` and `prev` |
| `split_direction` | `"auto"` | Dwindle: where new windows go. `"right"`, `"down"`, or `"auto"` for the longer side |
| `preserve_split` | `false` | Dwindle: keep the direction of a split when its shape changes |
| `master_ratio` | `0.55` | Master: share of the width for the master, 0.1 to 0.9 |
| `master_count` | `1` | Master: number of master windows |
| `focus_follows_mouse` | `true` | |
| `cursor_warping` | `false` | Move the mouse along when the keyboard moves the focus |
| `wallpaper` | not set | An image file for all monitors. Windows remembers it, also after HyprWin quits |
| `tray_icon` | `true` | The icon next to the clock, with a menu to pause, reload and quit |

Sizes are in pixels at 100% scaling and grow with the scaling of each monitor.

## Windows integration

Use the configured modifier alone with the mouse. Left drag moves a floating window or swaps tiles on drop.
Right drag picks a corner at press time. On a tile it moves the adjacent dividers. When there is no divider
on that side, it tries the opposite side. Scroll up for the previous workspace and down for the next.
Release the button to finish, even if you released the modifier first. Normal title-bar and edge drags still work.

To keep Windows keyboard shortcuts alongside mouse controls, start with this configuration.
The emergency shortcuts remain available. Add individual binds for actions you need.

```lua
config = {
    default_binds = false,
    mouse_binds = true,
    mouse_wheel_workspaces = true,
    smart_gaps = true,
}
bind("SUPER SHIFT", "T", "togglesplit")
```

To keep most built-ins and free specific Windows shortcuts instead, use `unbind("SUPER", "V")` for clipboard
history or `unbind("SUPER", "R")` for Run. Mouse controls can be disabled independently. Maximized,
fullscreen, disabled and ignored windows are excluded from modifier drags. Fixed-size windows keep their size.

HyprWin leaves Explorer, Snap, the taskbar, system tray and native virtual desktops installed and configured
as they are. Use one tiler at a time. If title-bar drags trigger unwanted snap previews, adjust
[Snap in System → Multitasking](https://support.microsoft.com/en-gb/windows/experience/snap-your-windows).
For more vertical space with the optional bar, Windows also supports
[taskbar auto-hide](https://support.microsoft.com/en-au/windows/experience/personalization/customize-the-taskbar-in-windows).
These are optional user preferences.

## Shortcuts

```lua
bind("SUPER", "B", "exec", "https://duckduckgo.com")
bind("SUPER SHIFT", "N", function()
    exec("notepad.exe")
end)
unbind("SUPER", "V")
```

`bind(modifiers, key, command, argument)` adds a shortcut or replaces one with the same keys.
`bind(modifiers, key, function)` runs Lua instead.

Keys are letters, digits, `F1` to `F24`, `RETURN`, `SPACE`, `TAB`, `ESCAPE`, `BACKSPACE`, `INSERT`, `DELETE`,
`HOME`, `END`, `PAGEUP`, `PAGEDOWN`, `LEFT`, `RIGHT`, `UP`, `DOWN`, `PRINT`, `PAUSE`, the punctuation keys
``; = , - . / ` [ \ ] '`` and `VOLUMEUP`, `VOLUMEDOWN`, `VOLUMEMUTE`, `MEDIAPLAY`, `MEDIANEXT`, `MEDIAPREV`, `MEDIASTOP`.

Windows does not let programs replace `SUPER+L` (lock) or `CTRL+ALT+DELETE`. `CTRL+ALT+SHIFT+P` and
`CTRL+ALT+SHIFT+Q` are reserved for pausing and quitting HyprWin.

| Command | Argument | Built-in shortcut |
|---|---|---|
| `close` | | `SUPER+Q` |
| `togglefloating` | | `SUPER+V` |
| `fullscreen` | | `SUPER+F` |
| `movefocus` | `left`, `right`, `up`, `down` | `SUPER` + arrows or `H/K/J` (left/up/down) |
| `movewindow` | same | `SUPER+SHIFT` + `H/L/K/J` or arrows |
| `resize` | same | `SUPER+ALT` + `H/L/K/J` or arrows (hold to repeat) |
| `layout` | `dwindle`, `master`, `toggle` | `SUPER+T` |
| `togglesplit` | | `SUPER+SHIFT+T` rotates the focused tile’s Dwindle split and pins its orientation until removed or rebuilt |
| `workspace` | `1` to `99`, `next`, `prev`, `special` | `SUPER` + `1` ... `9`, `0` |
| `movetoworkspace` | same | `SUPER+SHIFT` + `1` ... `9`, `0`. Goes there with the window |
| `movetoworkspacesilent` | same | Moves the window and stays |
| `togglespecialworkspace` | | `SUPER+S`. `SUPER+ALT+S` moves a window there |
| `launcher` | | `SUPER+R` |
| `wallpaper` | image file | |
| `exec` | program and arguments, file or URL | `SUPER+RETURN` opens `wt.exe` |
| `reload` | | `SUPER+SHIFT+R` |
| `quit` | | `CTRL+ALT+SHIFT+Q` |

## Window rules

```lua
windowrule("float", "CalculatorApp.exe")
windowrule("float", { process = "chrome.exe", title = "Picture in picture" })
windowrule("ignore", { class = "SomeWindowClass" })
windowrule("workspace", "Spotify.exe", 9)
windowrule("opacity", "WindowsTerminal.exe", 0.9)
windowrule("noanimation", "game.exe")
```

The rule is `float`, `tile`, `ignore` (leave the window alone completely), `workspace` (where it opens), `opacity`
(replaces `active_opacity` and `inactive_opacity`), or `noanimation`. Upper and lower case do not
matter, `title` matches any part of the title when the window opens, and the last matching rule wins.
`hyprwin --list` shows the process, class and title of every open window.

## Workspaces

```lua
workspacerule(3, { layout = "master", gaps_in = 0, gaps_out = 0 })
```

A workspace can have its own `layout`, `gaps_in` and `gaps_out`, and a `monitor` that it opens on.

As in Hyprland, all monitors share the workspaces, and each monitor shows one. An empty workspace opens on the
monitor you are on, and one with windows stays on its monitor. The workspaces of an unplugged monitor move to
another one, and go back when you plug it in again.

The special workspace is a scratchpad that appears on top of the current workspace.

Windows on other workspaces are hidden, also from the taskbar and `Alt+Tab`. If one of them activates itself, for
example because you clicked a link, HyprWin goes to its workspace.

## Monitors

```lua
monitor(1, { gaps_out = 20, wallpaper = "~/Pictures/left.jpg" })
monitor("DISPLAY2", { scale = 1.25, bar = false })
workspacerule(1, { monitor = 1 })
workspacerule(9, { monitor = 2 })
```

Monitors are numbered from left to right, starting at 1. The names are shown by `hyprwin msg monitors`.

| Setting | |
|---|---|
| `gaps_in`, `gaps_out` | A `workspacerule` for the same setting comes first |
| `scale` | Makes gaps, borders and the bar larger or smaller, on top of the scaling set in Windows. `0.25` to `4.0` |
| `wallpaper` | An image file |
| `bar` | `false` for no bar here |

## Bar

```lua
bar = {
    position = "top",
    left = { "workspaces" },
    center = { "title" },
    right = {
        "cpu", "memory",
        { "clock", format = "ddd d MMM  HH:mm" },
        { text = function() return "Hello " .. os.date("%A") end, interval = 60, on_click = function() exec("calc.exe") end },
    },
}
```

There is a bar on every monitor as soon as `bar` exists. Windows keeps its space free, so maximized windows stay
clear of it. The Windows taskbar stays where it is.

| Setting | Default | |
|---|---|---|
| `enabled` | `true` | `false` hides the bar, but the launcher still uses its colours and font |
| `position` | `"top"` | Or `"bottom"` |
| `height` | `30` | |
| `background`, `foreground`, `accent` | `"#1e1e2e"`, `"#cdd6f4"`, `"#89b4fa"` | |
| `opacity` | `0.9` | Of the background |
| `font`, `font_size` | `"Segoe UI"`, `13` | |
| `left`, `center`, `right` | `workspaces`; `title`; `cpu`, `memory`, `battery`, `clock` | Lists of widgets |

A widget is a name, or a table with a name and settings:

| Widget | Default `format` | |
|---|---|---|
| `workspaces` | | Click to go to one, or turn the mouse wheel anywhere on the bar |
| `title` | `"{}"` | Of the focused window |
| `layout` | `"{}"` | |
| `clock` | `"HH:mm"` | A [.NET date format](https://learn.microsoft.com/en-us/dotnet/standard/base-types/custom-date-and-time-format-strings) |
| `cpu`, `memory`, `battery` | `"CPU {}%"`, `"RAM {}%"`, `"BAT {}%"` | `battery` only shows up if there is one |

Your own widget is a table with a `text` function. It runs every `interval` seconds (default 1) and shows what it
returns; an empty text hides it. Any widget can have an `on_click` function. These functions hold up the window
manager while they run, so keep them short.

## Launcher

`SUPER+R` replaces the Run dialog of Windows. Type a part of a name, such as `vsc` for Visual Studio Code, and press
enter. It knows everything in the start menu. Without a match, enter runs what you typed as a command, file or address.

## Animations

```lua
curve("overshoot", { 0.05, 0.9, 0.1, 1.05 })
animation("windows", { duration = 300, curve = "overshoot" })
animation("open", { duration = 180, scale = 0.92 })
animation("workspaces", { style = "fade" })
animation("borderangle", { enabled = true, duration = 5000 })
```

| Animation | Default | |
|---|---|---|
| `open` | 160 ms, `easeOutQuint` | New tiles grow from the center. `scale` sets the starting fraction from 0.5 to 1, default 0.94 |
| `windows` | 250 ms, `easeOutQuint` | Moving and resizing |
| `fade` | 150 ms, `almostLinear` | A window opens, or its opacity changes with the focus |
| `workspaces` | 200 ms, `easeOutQuint` | `style` is `"slide"` (a short way, while fading) or `"fade"` |
| `border` | 250 ms, `easeOutQuint` | Colour changes with the focus |
| `borderangle` | off, 5000 ms, `linear` | Turns the gradient of the active border. The duration is one full turn |

Each has `enabled`, `duration` in milliseconds and `curve`. The curves are `linear`, `almostLinear`, `easeOutQuint`,
`easeInOutCubic`, `quick`, and your own: `curve(name, { x1, y1, x2, y2 })` takes the same numbers as `cubic-bezier` in CSS.

Drag updates track the pointer directly. Window animation resumes on drop. When `animations` is unset,
changes to the Windows animation setting take effect while HyprWin runs.

If a program flickers, turns black or resizes slowly, give it `windowrule("noanimation", ...)`. Without opacity
settings, HyprWin then leaves its appearance alone.

**Blur** uses the same effect as Windows' own acrylic surfaces. Windows replaces it with a solid colour without a
GPU, in battery saver, and when "Transparency effects" is off in its settings. The test machine has no GPU, so this
has not been seen working yet.

## Events and functions

```lua
on("start", function() exec("wt.exe") end)
on("window_open", function(window)
    if window.process == "Spotify.exe" then dispatch("movefocus", "left") end
end)
```

| | |
|---|---|
| `on("start", f)` | Once, when HyprWin has started. Not on reload |
| `on("workspace", f)` | A monitor shows another workspace. `f` receives a table with its `name` |
| `on("window_open", f)`, `on("window_close", f)`, `on("focus", f)` | `f` receives a table with `process`, `class` and `title` |
| `exec(command)` | Starts a program. Only inside `bind` and `on` functions |
| `dispatch(command, argument)` | Runs any command from the table above. Same restriction |
| `require("theme")` | Loads `theme.lua` from the config folder |

Scripts outside of the config can do the same, see [IPC.md](IPC.md).

A function that runs for more than two seconds is stopped, because the window manager waits for it.
