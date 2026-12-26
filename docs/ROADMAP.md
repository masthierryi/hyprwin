# Roadmap

Every milestone ends with a usable program and a green end-to-end test.

## Done

**1. Foundation:** lifecycle, window enumeration and events, positioning, logging, crash and exit restore.

**2. Window manager:** automatic tiling, dwindle, floating, focus, gaps, borders, DPI-scaled sizes.
Brought forward because the program is unusable without them: a built-in keymap, one layout per monitor,
and mouse swap and resize.

### Not yet tested on real hardware

CI has one monitor at 100% scaling and runs as administrator. Please try, with `--debug`:

- two or more monitors, different scaling per monitor, plugging and unplugging
- windows running as administrator while HyprWin does not
- UWP apps (Settings, Calculator), games, fullscreen video
- Windows 10

### Known limits

- A focused tiled window covers floating windows. Hyprland keeps floating windows on top.
- Pausing forgets which windows were toggled to floating.
- Switching native virtual desktops makes windows lose their place in the layout.
- Border corners are not anti-aliased (milestone 6).

## Next

**3. Lua:** `init.lua`, `config`, `bind()`, `windowrule()`, reload, errors with file and line, and keeping
the last good config when a reload fails.

**4. Input:** resizing and moving with the keyboard, fullscreen, master layout and layout switching, focus
follows mouse, `preserve_split` and split direction.

**5. Workspaces:** ten workspaces, special workspace, assignments, per-workspace layout. First the
crash-safe hiding described in the architecture.

**6. Visuals:** measure the two animation methods, then window, workspace and border animations, opacity,
smoother borders, blur if possible.

**7. Advanced:** per-monitor settings and workspaces, named-pipe IPC, bar, launcher, wallpaper.
