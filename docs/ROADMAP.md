# Roadmap

Every milestone ends with a usable program and a green end-to-end test.

## Done

**1. Foundation:** lifecycle, window enumeration and events, positioning, logging, crash and exit restore.

**2. Window manager:** automatic tiling, dwindle, floating, focus, gaps, borders, DPI-scaled sizes.
Brought forward because the program is unusable without them: a built-in keymap, one layout per monitor,
and mouse swap and resize.

**3. Lua:** `init.lua`, settings, shortcuts, window rules, events, functions, reload on save, error banner.

**4. Input:** fullscreen, resizing and moving with the keyboard, master layout, layout switching, focus follows
mouse, split options. Floating windows now stay above tiled ones.

**5. Workspaces:** ten and more, special workspace, window assignments, layout and gaps per workspace, workspaces
shared between monitors, assignments that survive a restart, recovery of hidden windows after a crash.

### Not yet tested on real hardware

CI has one monitor at 100% scaling and runs as administrator. Please try, with `--debug`:

- two or more monitors, different scaling per monitor, plugging and unplugging. Which workspace goes where is
  covered by unit tests, but moving the actual windows is not
- windows running as administrator while HyprWin does not
- UWP apps (Settings, Calculator), games, fullscreen video
- Windows 10

### Known limits

- The title bar stays visible in fullscreen (`Win+F`). An app's own fullscreen (usually `F11`) hides it.
- `resize` in the master layout only moves the line between master and stack.
- Tool palettes that belong to a window stay on screen when its workspace is hidden.
- Windows of programs running as administrator stay visible on every workspace.
- Nothing shows which workspace you are on until there is a bar (milestone 7).
- Switching native virtual desktops makes windows lose their place in the layout.
- Border corners are not anti-aliased (milestone 6).

## Next

**6. Visuals:** measure the two animation methods, then window, workspace and border animations, opacity,
smoother borders, blur if possible.

**7. Advanced:** per-monitor settings and workspaces, named-pipe IPC, bar, launcher, wallpaper.
