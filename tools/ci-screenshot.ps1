# Only capture the disposable GitHub-hosted desktop. Never capture a developer's screen.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { return }
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
$dir = New-Item -ItemType Directory -Path "$PSScriptRoot/../artifacts/test" -Force
$bounds = [System.Windows.Forms.SystemInformation]::VirtualScreen
$bitmap = [System.Drawing.Bitmap]::new($bounds.Width, $bounds.Height)
try {
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try { $graphics.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size) }
    finally { $graphics.Dispose() }
    $bitmap.Save((Join-Path $dir.FullName "failure-$(Get-Date -Format HHmmssfff).png"), [System.Drawing.Imaging.ImageFormat]::Png)
}
finally { $bitmap.Dispose() }
