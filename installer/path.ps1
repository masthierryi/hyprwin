# Adds a folder to the user's PATH or removes it: path.ps1 add|remove <folder>
param([ValidateSet('add', 'remove')] $Action, [Parameter(Mandatory)] [string] $Folder)
$ErrorActionPreference = 'Stop'
$key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
# Unexpanded, so that entries such as %USERPROFILE%\bin stay as they are.
$old = $key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
$entries = @($old -split ';' | Where-Object { $_ -and $_.TrimEnd('\') -ne $Folder })
if ($Action -eq 'add') { $entries += $Folder }
$new = $entries -join ';'
if ($new -eq $old) { return }
$key.SetValue('Path', $new, 'ExpandString')
# Setting any variable this way tells running programs that the environment changed.
[Environment]::SetEnvironmentVariable('HyprWinSetup', $null, 'User')
