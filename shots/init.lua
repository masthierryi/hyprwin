config = {
    gaps_in = 6,
    gaps_out = 14,
    border_size = 3,
    active_border = { "#89b4fa", "#cba6f7", "#f38ba8", angle = 45 },
    inactive_border = "#45475a",
    inactive_opacity = 0.92,
    animations = true,
    wallpaper = "C:/shots/wallpaper.png",
}

bar = {
    left = { "workspaces", "layout" },
    center = { "title" },
    right = { "cpu", "memory", { "clock", format = "ddd d MMM  HH:mm" } },
}

animation("windows", { duration = 450 })
animation("workspaces", { duration = 400 })

bind("SUPER", "B", "exec", "msedge.exe")
bind("SUPER", "E", "exec", "explorer.exe")

windowrule("float", { process = "charmap.exe" })
workspacerule(2, { layout = "master" })
