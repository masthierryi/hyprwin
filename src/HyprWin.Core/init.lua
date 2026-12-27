-- HyprWin configuration. Saved changes are applied immediately.
-- Every setting and command is described in docs/CONFIG.md of https://github.com/wcif/hyprwin

config = {
    modkey = "SUPER", -- the key used by the built-in shortcuts

    gaps_in = 5,
    gaps_out = 10,
    smart_gaps = false, -- no gaps or border when there is only one window

    layout = "dwindle", -- or "master"
    workspaces = 10,

    default_binds = true, -- false keeps only explicit keyboard binds and the emergency shortcuts
    mouse_binds = true, -- modkey + left drag moves, right drag resizes
    mouse_wheel_workspaces = true, -- modkey + wheel over a managed window
    drag_threshold = 4,
    focus_follows_mouse = true,
    cursor_warping = false, -- move the mouse along when the keyboard moves the focus

    border_size = 2,
    active_border = "#89b4fa",
    inactive_border = "#45475a",
    -- active_border = { "#89b4fa", "#cba6f7", angle = 45 }, -- a gradient

    -- active_opacity = 1.0,
    -- inactive_opacity = 0.9,

    -- animations = false, -- without this, the "Animation effects" switch of Windows decides
    animation_speed = 1.0,
}

-- animation("open", { duration = 160, scale = 0.94 })
-- animation("windows", { duration = 250, curve = "easeOutQuint" })
-- animation("borderangle", { enabled = true }) -- turns the border gradient

-- A status bar. Remove the dashes to turn it on.
-- bar = {
--     left = { "workspaces" },
--     center = { "title" },
--     right = { "cpu", "memory", "battery", { "clock", format = "ddd d MMM  HH:mm" } },
-- }

-- The built-in shortcuts are listed in CONFIG.md. bind() adds to them or replaces them, unbind() removes one.
-- bind("SUPER", "B", "exec", "https://duckduckgo.com")
-- bind("SUPER", "N", function() exec("notepad.exe") end)
-- unbind("SUPER", "V")

-- "float", "tile" or "ignore"
windowrule("float", "CalculatorApp.exe")
windowrule("float", "Taskmgr.exe")
-- windowrule("workspace", "Spotify.exe", 9)
-- windowrule("float", { process = "chrome.exe", title = "Picture in picture" })

-- workspacerule(3, { layout = "master", gaps_in = 0 })

-- on("start", function() exec("wt.exe") end)
