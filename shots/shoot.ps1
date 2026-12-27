Add-Type -AssemblyName System.Drawing, System.Windows.Forms
Add-Type -ReferencedAssemblies System.Drawing.Common, System.Drawing.Primitives, System.Windows.Forms, System.Collections, System.Threading.Thread, System.Runtime, System.Private.Windows.GdiPlus, System.Private.Windows.Core, System.Windows.Forms.Primitives, System.Linq, System.Console, System.Diagnostics.Process, System.ComponentModel.Primitives -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Threading; using System.Runtime.InteropServices;
public static class Cam {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
  static int W => GetSystemMetrics(0); static int H => GetSystemMetrics(1);
  static List<(long, Bitmap)> frames = new(); static Thread t; static volatile bool on;
  static Bitmap Grab() { var b = new Bitmap(W, H, PixelFormat.Format32bppRgb); using var g = Graphics.FromImage(b); g.CopyFromScreen(0, 0, 0, 0, b.Size); return b; }
  static void Out(string name, byte[] d) { var s = Convert.ToBase64String(d); int n = 0; for (int i = 0; i < s.Length; i += 8000) Console.WriteLine("IMG:" + name + ":" + n++ + ":" + s.Length + ":" + s.Substring(i, Math.Min(8000, s.Length - i))); }
  public static void Still(string name) { using var b = Grab(); var m = new MemoryStream(); b.Save(m, ImageFormat.Png); Out(name + ".png", m.ToArray()); }
  public static void Start() { on = true; var c = System.Diagnostics.Stopwatch.StartNew(); t = new Thread(() => { long next = 0; while (on) { while (c.ElapsedMilliseconds < next) Thread.Sleep(1); long at = c.ElapsedMilliseconds; next = at + 60; using var b = Grab(); var s = new Bitmap(W / 2, H / 2, PixelFormat.Format24bppRgb); using (var g = Graphics.FromImage(s)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear; g.DrawImage(b, 0, 0, s.Width, s.Height); } frames.Add((at, s)); } }); t.Start(); }
  public static void Stop() { on = false; t.Join(); int i = 0; foreach (var (at, b) in frames) { var m = new MemoryStream(); var enc = Array.Find(ImageCodecInfo.GetImageEncoders(), e => e.MimeType == "image/jpeg"); var p = new EncoderParameters(1); p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L); b.Save(m, enc, p); Out($"f{i++:000}_{at:00000}.jpg", m.ToArray()); } }
  public static void Wallpaper(string file) { using var b = new Bitmap(W, H); using var g = Graphics.FromImage(b); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    using (var l = new System.Drawing.Drawing2D.LinearGradientBrush(new Point(0, 0), new Point(W, H), Color.FromArgb(30, 30, 46), Color.FromArgb(69, 54, 104))) g.FillRectangle(l, 0, 0, W, H);
    var r = new (int, int, int, Color)[] { (W / 5, H, H * 9 / 10, Color.FromArgb(38, 137, 180, 250)), (W * 4 / 5, H / 6, H * 3 / 4, Color.FromArgb(34, 243, 139, 168)), (W / 2, H * 3 / 5, H / 2, Color.FromArgb(30, 203, 166, 247)) };
    foreach (var (x, y, d, c) in r) for (int k = 0; k < 6; k++) { using var br = new SolidBrush(Color.FromArgb(c.A / 3, c)); int s = d - k * d / 8; g.FillEllipse(br, x - s / 2, y - s / 2, s, s); }
    b.Save(file, ImageFormat.Png); }
}
'@
try { Set-DisplayResolution -Width 1600 -Height 900 -Force } catch { "resolution: $_" }
Start-Sleep 3
"SCREEN $([Cam]::GetSystemMetrics(0)) x $([Cam]::GetSystemMetrics(1))"
$dark = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
Set-ItemProperty $dark AppsUseLightTheme 0; Set-ItemProperty $dark SystemUsesLightTheme 0
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced' HideIcons 1
Set-ItemProperty 'HKCU:\Control Panel\Desktop' PaintDesktopVersion 0
Stop-Process -Name explorer -Force; Start-Sleep 6 # it starts again by itself, with the new settings
Get-Process SystemProperties* -ErrorAction SilentlyContinue | Stop-Process -Force
New-Item -ItemType Directory C:\shots -Force | Out-Null
Copy-Item shots\* C:\shots; [Cam]::Wallpaper('C:\shots\wallpaper.png')
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 2
$dir = (Resolve-Path artifacts/hyprwin).Path; $env:PATH = "$dir;$env:PATH"
function Msg { & "$dir\hyprwin.exe" msg @args | Out-Null }
[Cam]::SetCursorPos(2, 2)
Start-Process "$dir\hyprwin.exe" -ArgumentList '--debug --config C:\shots\init.lua' -RedirectStandardOutput C:\shots\out.txt; Start-Sleep 4
Start-Process wt.exe -ArgumentList '-w new --title PowerShell powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File C:\shots\term.ps1'; Start-Sleep 4
Start-Process msedge -ArgumentList '--no-first-run --no-default-browser-check --force-dark-mode --enable-features=WebContentsForceDark --user-data-dir=C:\shots\edge --new-window https://github.com/wcif/hyprwin'; Start-Sleep 9
Start-Process explorer 'C:\Program Files'; Start-Sleep 12
& "$dir\hyprwin.exe" msg windows
[Cam]::Still('tiled')
Msg dispatch launcher; Start-Sleep 3
[System.Windows.Forms.SendKeys]::SendWait('vis'); Start-Sleep 1
[Cam]::Still('launcher')
[System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep 1
# a second workspace with the master layout
Msg dispatch workspace 2; Start-Sleep 1
Start-Process wt.exe -ArgumentList '-w new --title init.lua powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File C:\shots\config.ps1'; Start-Sleep 4
Start-Process msedge -ArgumentList '--force-dark-mode --user-data-dir=C:\shots\edge --new-window https://github.com/wcif/hyprwin/blob/HEAD/docs/CONFIG.md'; Start-Sleep 8
Start-Process explorer 'C:\Windows'; Start-Sleep 4
[Cam]::Still('master')
Msg dispatch workspace 1; Start-Sleep 2
[Cam]::Start(); Start-Sleep -Milliseconds 700
Msg dispatch movewindow left; Start-Sleep -Milliseconds 900
Msg dispatch movewindow right; Start-Sleep -Milliseconds 900
Msg dispatch layout master; Start-Sleep -Milliseconds 900
Msg dispatch layout dwindle; Start-Sleep -Milliseconds 900
Msg dispatch workspace 2; Start-Sleep -Milliseconds 1100
Msg dispatch workspace 1; Start-Sleep -Milliseconds 900
[Cam]::Stop()
Msg quit; Start-Sleep 2
Get-Content C:\shots\out.txt | Select-String 'WARN|ERROR'
