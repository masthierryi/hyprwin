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
| `gaps_in`, `gaps_out` | `5`, `10` | Space around each window, and at the screen edge |
| `smart_gaps` | `false` | No gaps or border when a monitor has only one tiled window |
| `border_size` | `2` | `0` turns borders off |
| `active_border`, `inactive_border` | `"#89b4fa"`, `"#45475a"` | |
| `layout` | `"dwindle"` | Or `"master"` |
| `workspaces` | `10` | How many have shortcuts and take part in `next` and `prev` |
| `split_direction` | `"auto"` | Dwindle: where new windows go. `"right"`, `"down"`, or `"auto"` for the longer side |
| `preserve_split` | `false` | Dwindle: keep the direction of a split when its shape changes |
| `master_ratio` | `0.55` | Master: share of the width for the master, 0.1 to 0.9 |
| `master_count` | `1` | Master: number of master windows |
| `focus_follows_mouse` | `true` | |
| `cursor_warping` | `false` | Move the mouse along when the keyboard moves the focus |

Sizes are in pixels at 100% scaling and grow with the scaling of each monitor.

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
| `movefocus` | `left`, `right`, `up`, `down` | `SUPER` + `H/L/K/J` or arrows |
| `movewindow` | same | `SUPER+SHIFT` + `H/L/K/J` or arrows |
| `resize` | same | `SUPER+ALT` + `H/L/K/J` or arrows (hold to repeat) |
| `layout` | `dwindle`, `master`, `toggle` | `SUPER+T` |
| `workspace` | `1` to `99`, `next`, `prev`, `special` | `SUPER` + `1` ... `9`, `0` |
| `movetoworkspace` | same | `SUPER+SHIFT` + `1` ... `9`, `0`. Goes there with the window |
| `movetoworkspacesilent` | same | Moves the window and stays |
| `togglespecialworkspace` | | `SUPER+S`. `SUPER+ALT+S` moves a window there |
| `exec` | program and arguments, file or URL | `SUPER+RETURN` opens `wt.exe` |
| `reload` | | `SUPER+SHIFT+R` |

## Window rules

```lua
windowrule("float", "CalculatorApp.exe")
windowrule("float", { process = "chrome.exe", title = "Picture in picture" })
windowrule("ignore", { class = "SomeWindowClass" })
windowrule("workspace", "Spotify.exe", 9)
```

The rule is `float`, `tile`, `ignore` (leave the window alone completely), or `workspace` (where it opens). Upper and lower case do not
matter, `title` matches any part of the title when the window opens, and the last matching rule wins.
`hyprwin --list` shows the process, class and title of every open window.

## Workspaces

```lua
workspacerule(3, { layout = "master", gaps_in = 0, gaps_out = 0 })
```

A workspace can have its own `layout`, `gaps_in` and `gaps_out`.

As in Hyprland, all monitors share the workspaces, and each monitor shows one. An empty workspace opens on the
monitor you are on, and one with windows stays on its monitor. The workspaces of an unplugged monitor move to
another one, and go back when you plug it in again.

The special workspace is a scratchpad that appears on top of the current workspace.

Windows on other workspaces are hidden, also from the taskbar and `Alt+Tab`. If one of them activates itself, for
example because you clicked a link, HyprWin goes to its workspace.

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
| `on("window_open", f)`, `on("window_close", f)`, `on("focus", f)` | `f` receives a table with `process`, `class` and `title` |
| `exec(command)` | Starts a program. Only inside `bind` and `on` functions |
| `dispatch(command, argument)` | Runs any command from the table above. Same restriction |
| `require("theme")` | Loads `theme.lua` from the config folder |

A function that runs for more than two seconds is stopped, because the window manager waits for it.
