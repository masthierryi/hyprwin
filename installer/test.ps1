# Installs, updates and uninstalls for real. For CI: it changes the current user's setup.
$ErrorActionPreference = 'Stop'
$setup = (Get-ChildItem "$PSScriptRoot/../artifacts/HyprWin-Setup-*.exe").FullName
$folder = "$env:LOCALAPPDATA\Programs\HyprWin"
$exe = "$folder\hyprwin.exe"
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$environment = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
function RawPath { $environment.GetValue('Path', '', 'DoNotExpandEnvironmentNames') }
function Autostart { (Get-ItemProperty $run).HyprWin }
function Check($what, $ok) { if ($ok) { "ok   $what" } else { Write-Error "FAIL $what" } }
function Install { $p = Start-Process $setup /S -Wait -PassThru; Check 'setup succeeds' ($p.ExitCode -eq 0) }
function Running { @(Get-Process hyprwin -ErrorAction SilentlyContinue).Count }
function WaitUntil($condition) { foreach ($i in 1..50) { if (& $condition) { return $true }; Start-Sleep -Milliseconds 200 }; $false }

$environment.SetValue('Path', '%USERPROFILE%\bin;' + (RawPath), 'ExpandString')
$before = RawPath

Install
Check 'program, licences and shortcut are there' ((Test-Path $exe) -and (Test-Path "$folder\licenses\NLua.txt") -and (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\HyprWin.lnk"))
Check 'it starts with Windows' ((Autostart) -eq "`"$exe`"")
Check 'it is on the PATH, and the rest of the PATH is untouched' ((RawPath) -eq (@($before.TrimEnd(';'), $folder) -join ';'))

# Update while it runs and hides a window on another workspace.
$notepad = Start-Process notepad -PassThru
Start-Process $exe
Check 'the installed program runs' (WaitUntil { (& $exe msg windows) -match 'notepad' })
& $exe msg dispatch workspace 5 | Out-Null
Start-Sleep 1
Remove-ItemProperty $run HyprWin
Install
Check 'the update closed the running program' ((Running) -eq 0)
$notepad.Refresh()
Check 'and brought hidden windows back' ($notepad.MainWindowHandle -ne 0)
Check 'it keeps the choice not to start with Windows' ($null -eq (Autostart))
Check 'the PATH has it only once' (@((RawPath) -split ';' -eq $folder).Count -eq 1)

Start-Process $exe
Check 'the updated program runs' (WaitUntil { (& $exe msg windows) -match 'notepad' })
Start-Process "$folder\uninstall.exe" /S -Wait # hands over to a copy of itself, so wait for the result
Check 'uninstalling removes everything' (WaitUntil { -not (Test-Path $folder) -and -not (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\HyprWin') })
Check 'closes the program' ((Running) -eq 0)
Check 'restores the PATH' ((RawPath) -eq $before.TrimEnd(';'))
Check 'and keeps the settings' (Test-Path "$env:USERPROFILE\.config\hyprwin\init.lua")
Stop-Process $notepad
'All passed'
