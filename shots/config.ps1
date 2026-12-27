$Host.UI.RawUI.WindowTitle = 'init.lua'
Clear-Host
$e = [char]27
''
foreach ($line in Get-Content C:\shots\init.lua) {
    $line = $line -replace '("[^"]*")', "$e[38;2;166;227;161m`$1$e[0m"
    $line = $line -replace '\b(true|false|\d+(\.\d+)?)(?=[ ,)}]|$)', "$e[38;2;250;179;135m`$1$e[0m"
    $line = $line -replace '^(\w+)(?=\()', "$e[38;2;137;180;250m`$1$e[0m"
    $line = $line -replace '^(config|bar)', "$e[38;2;203;166;247m`$1$e[0m"
    "  $line"
}
Start-Sleep 600
