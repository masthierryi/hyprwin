$Host.UI.RawUI.WindowTitle = 'PowerShell'
Clear-Host
$e = [char]27
"`n  $e[38;2;137;180;250mHyprWin$e[0m  a tiling window manager for Windows`n"
'  ' + ((@('243;139;168','250;179;135','249;226;175','166;227;161','137;220;235','137;180;250','203;166;247') | ForEach-Object { "$e[48;2;${_}m    $e[0m" }) -join '') + "`n"
"$e[38;2;166;227;161m>$e[0m hyprwin msg windows | ConvertFrom-Json"
Start-Sleep 21
hyprwin msg windows | ConvertFrom-Json | Format-Table process, workspace, width, height
"$e[38;2;166;227;161m>$e[0m "
Start-Sleep 600
