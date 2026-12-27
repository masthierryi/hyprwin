# Controlling HyprWin from scripts

`hyprwin msg <request>` sends a request to the running HyprWin and prints the answer as JSON. The exit code is 1 if
it is an error.

```powershell
hyprwin msg activewindow
hyprwin msg dispatch workspace 3
hyprwin msg dispatch exec notepad.exe
(hyprwin msg windows | ConvertFrom-Json) | Where-Object workspace -eq "2"
```

| Request | Answer |
|---|---|
| `windows` | All managed windows: `hwnd`, `process`, `class`, `title`, `workspace`, `floating`, `fullscreen`, `visible`, `minimized`, `focused`, `x`, `y`, `width`, `height` |
| `activewindow` | The same for the focused window, or `{}` |
| `workspaces` | Workspaces that are visible or have windows: `name`, `visible`, `focused`, `monitor`, `layout`, `windows` (a number) |
| `monitors` | `number`, `device`, `x`, `y`, `width`, `height`, `scale`, `workspace`, `focused` |
| `dispatch <command> <argument>` | Runs a command from [CONFIG.md](CONFIG.md#shortcuts). `{"ok":true}` or `{"error":"..."}` |
| `reload`, `quit` | Reloads the config, quits HyprWin. These also work while it is paused |
| `subscribe` | Stays connected and prints a line for every event |

Events have `event`, and either `process`, `class` and `title`, or `workspace`:

```json
{"event":"focus","workspace":null,"process":"notepad.exe","class":"Notepad","title":"Untitled - Notepad"}
{"event":"workspace","workspace":"2","process":null,"class":null,"title":null}
```

They are `window_open`, `window_close`, `focus` and `workspace`, the same as for `on()` in the config.

## Without the command line tool

Connect to the named pipe `\\.\pipe\hyprwin-<user name>`, write one line of UTF-8 with the request, and read one line
back. After `subscribe`, keep reading. One connection is good for one request. New fields may be added to answers.

Only programs of the same user can connect. If HyprWin runs as administrator, they have to as well, because `exec`
would otherwise give them administrator rights.
