-- Runs before init.lua and wraps the host functions, so that errors point at the user's line.
local expired, log, read_module = host_expired, host_log, host_read_module

local function export(name)
    local host = _G["host_" .. name]
    _G["host_" .. name] = nil
    _G[name] = function(a, b, c, d)
        local caller = debug.getinfo(2, "Sl")
        local where = caller and caller.currentline > 0 and caller.short_src .. ":" .. caller.currentline .. ": " or ""
        local problem = host(where, a, b, c, d)
        if problem then error(where .. problem, 0) end
    end
end

for _, name in ipairs { "bind", "unbind", "windowrule", "workspacerule", "monitor", "curve", "animation", "on", "dispatch" } do export(name) end

function exec(command)
    return dispatch("exec", command)
end

function print(...)
    local parts = table.pack(...)
    for i = 1, parts.n do parts[i] = tostring(parts[i]) end
    log(table.concat(parts, "\t"))
end

-- require() reads through the host: Lua's own file functions fail on paths with non-ASCII characters.
package.searchers = { package.searchers[1], function(name)
    local source = read_module(name)
    if not source then return "\n\tno file '" .. name:gsub("%.", "/") .. ".lua' next to init.lua" end
    return assert(load(source, "@" .. name:gsub("%.", "/") .. ".lua"))
end }

-- An endless loop in the config must not freeze the desktop.
debug.sethook(function()
    if expired() then error("this took too long and was stopped", 2) end
end, "", 100000)

host_expired, host_log, host_read_module = nil, nil, nil
