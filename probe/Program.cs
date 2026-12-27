using System.Diagnostics; using System.Numerics; using System.Runtime.InteropServices;
using HyprWin.Core; using HyprWin.Win32; using static HyprWin.Win32.Native;
using Windows.UI.Composition; using Windows.UI.Composition.Desktop; using WinRT;
unsafe class P {
 [DllImport("dwmapi.dll")] static extern int DwmFlush();
 [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(nint d, nint s, out nint t);
 [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(nint t, ref TP p);
 [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(nint t);
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int a, ref int v, int s);
 [DllImport("user32.dll", EntryPoint="SetWindowLongW")] static extern int SetWindowLong(nint h, int i, int v);
 [DllImport("gdi32.dll")] static extern uint GetPixel(nint dc, int x, int y);
 [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(DQ o, out nint c);
 [StructLayout(LayoutKind.Sequential)] struct DQ { public int Size, Thread, Apt; }
 [StructLayout(LayoutKind.Sequential)] struct TP { public uint Flags; public RECT Dst, Src; public byte Opacity; public int Visible, ClientOnly; }
 [DllImport("user32.dll")] static extern int PeekMessageW(out MSG m, nint h, uint a, uint b, uint r);
 static void Pump(int ms){ var s=Stopwatch.StartNew(); while(s.ElapsedMilliseconds<ms){ while(PeekMessageW(out var m,0,0,0,1)!=0) DispatchMessage(m); Thread.Sleep(5);} }
 static uint Pix(int x,int y){ var dc=GetDC(0); var c=GetPixel(dc,x,y); ReleaseDC(0,dc); return c; }
 static nint Main_(string exe,string args=""){ var before=All(); Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=true}); for(int i=0;i<80;i++){ Thread.Sleep(150); foreach(var h in All()) if(!before.Contains(h)&&Window.IsShown(h)&&WindowClassifier.Classify(Window.Info(h),new Config())==WindowKind.Tile) { Thread.Sleep(1200); return h; } } return 0; }
 static HashSet<nint> All(){ var l=new HashSet<nint>(); EnumWindows((h,_)=>{l.Add(h);return true;},0); return l; }
 static WndProc proc=(h,m,w,l)=>DefWindowProc(h,m,w,l);
 static void Rate(string name, nint h, bool resize){
  var sw=Stopwatch.StartNew(); int sent=0, seen=0, flushes=0; double worst=0,last=0; Rect want=default, prev=Window.OuterRect(h);
  while(sw.ElapsedMilliseconds<1500){ DwmFlush(); flushes++; double t=(1-Math.Cos(sw.ElapsedMilliseconds/1500.0*Math.PI*4))/2;
   var now=Window.OuterRect(h); if(now!=prev){ seen++; double ms=sw.Elapsed.TotalMilliseconds; worst=Math.Max(worst,ms-last); last=ms; prev=now; }
   if(want!=default && now!=want && sw.Elapsed.TotalMilliseconds-last<100) continue;
   want=new Rect(20+(int)(300*t),20, resize?500+(int)(300*t):600, resize?400+(int)(200*t):450);
   SetWindowPos(h,0,want.X,want.Y,want.Width,want.Height,SWP_NOZORDER|SWP_NOACTIVATE|SWP_ASYNCWINDOWPOS|(resize||sent==0?0:SWP_NOSIZE)); sent++; }
  Console.WriteLine($"P1 {name,-10} {(resize?"resize":"move  ")}: compositor {flushes/1.5:0} Hz, window reached {seen/1.5:0} positions/s, longest gap {worst:0} ms");
 }
 [STAThread] static void Main(string[] a){
  Console.WriteLine($"OS {Environment.OSVersion.Version}, cpus {Environment.ProcessorCount}");
  foreach(var h0 in All()) if(Window.IsShown(h0)&&WindowClassifier.Classify(Window.Info(h0),new Config())!=WindowKind.Ignore) ShowWindowAsync(h0,SW_SHOWMINNOACTIVE);
  nint note=Main_("notepad.exe"), exp=Main_("explorer.exe","C:\\Windows"), edge=Main_("msedge.exe","--no-first-run --new-window https://github.com");
  foreach(var (n,h) in new[]{("notepad",note),("explorer",exp),("edge",edge)}){ if(h==0){Console.WriteLine($"{n} not found");continue;} ShowWindowAsync(h,SW_SHOWNOACTIVATE); Thread.Sleep(300); SetForegroundWindow(h); Rate(n,h,false); Rate(n,h,true); }
  foreach(var h in new[]{exp,edge}) if(h!=0) ShowWindowAsync(h,SW_SHOWMINNOACTIVE);
  RegisterClass("Probe",proc);
  // P5 layered toggle
  var sw=Stopwatch.StartNew(); int ex=GetWindowLong(note,GWL_EXSTYLE); SetWindowLong(note,GWL_EXSTYLE,ex|(int)WS_EX_LAYERED); double t1=sw.Elapsed.TotalMilliseconds; SetLayeredWindowAttributes(note,0,255,2); Console.WriteLine($"P5 make layered {t1:0.00} ms, alpha {sw.Elapsed.TotalMilliseconds-t1:0.00} ms");
  // P2 thumbnail
  SetWindowPos(note,0,20,20,400,300,SWP_NOACTIVATE); Thread.Sleep(300);
  nint host=CreateWindowEx(WS_EX_TOPMOST|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,"Probe","",WS_POPUP,500,20,450,350,0,0,GetModuleHandle(0),0); ShowWindow(host,SW_SHOWNOACTIVATE);
  Console.WriteLine($"P2 register 0x{DwmRegisterThumbnail(host,note,out var th):X}");
  void Thumb(string s){ var p=new TP{Flags=0x1|0x4|0x8,Dst=new RECT{Right=400,Bottom=300},Opacity=255,Visible=1}; int hr=DwmUpdateThumbnailProperties(th,ref p); Pump(500); Console.WriteLine($"P2 {s}: hr {hr:X} real {Pix(220,170):X6} thumbnail {Pix(700,170):X6}"); }
  Thumb("normal"); SetLayeredWindowAttributes(note,0,0,2); Thumb("source alpha 0"); SetLayeredWindowAttributes(note,0,1,2); Thumb("source alpha 1"); SetLayeredWindowAttributes(note,0,255,2);
  SetWindowPos(note,0,-5000,20,400,300,SWP_NOACTIVATE); Thumb("source off-screen"); SetWindowPos(note,0,20,20,400,300,SWP_NOACTIVATE); ShowWindow(note,SW_HIDE); Thumb("source hidden"); ShowWindow(note,SW_SHOWNOACTIVATE);
  DwmUnregisterThumbnail(th); DestroyWindow(host);
  // P3 / P4 composition
  Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new DQ{Size=12,Thread=2,Apt=2},out _));
  var c=new Compositor(); nint unk=((IWinRTObject)c).NativeObject.ThisPtr; var iid=new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"); Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unk,in iid,out nint interop));
  DesktopWindowTarget Target(nint h){ nint raw; Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint,nint,int,nint*,int>)(*(void***)interop)[3])(interop,h,0,&raw)); return DesktopWindowTarget.FromAbi(raw); }
  nint Make(int x,int y,int w,int h){ return CreateWindowEx(0x00200000|WS_EX_LAYERED|WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,"Probe","",WS_POPUP,x,y,w,h,0,0,GetModuleHandle(0),0); }
  SetWindowPos(note,0,300,300,400,300,SWP_NOACTIVATE); ShowWindowAsync(exp,SW_SHOWNOACTIVATE); Thread.Sleep(500); SetWindowPos(exp,0,100,100,700,560,SWP_NOACTIVATE); SetForegroundWindow(note); Thread.Sleep(500);
  nint b=Make(280,280,440,340); int one=1; Console.WriteLine($"P4 USE_HOSTBACKDROPBRUSH 0x{DwmSetWindowAttribute(b,17,ref one,4):X}");
  var root=c.CreateContainerVisual(); var tg=Target(b); tg.Root=root;
  var back=c.CreateSpriteVisual(); back.Size=new Vector2(400,300); back.Offset=new Vector3(20,20,0); back.Brush=c.CreateHostBackdropBrush(); root.Children.InsertAtTop(back);
  var shape=c.CreateShapeVisual(); shape.Size=new Vector2(440,340); var g=c.CreateRoundedRectangleGeometry(); g.Offset=new Vector2(10,10); g.Size=new Vector2(420,320); g.CornerRadius=new Vector2(18,18);
  var sp=c.CreateSpriteShape(g); sp.StrokeThickness=6; var br=c.CreateLinearGradientBrush(); br.ColorStops.Add(c.CreateColorGradientStop(0,Windows.UI.Color.FromArgb(255,0x89,0xb4,0xfa))); br.ColorStops.Add(c.CreateColorGradientStop(1,Windows.UI.Color.FromArgb(255,0xf3,0x8b,0xa8))); br.EndPoint=new Vector2(1,1); sp.StrokeBrush=br; shape.Shapes.Add(sp); root.Children.InsertAtTop(shape);
  ShowWindow(b,SW_SHOWNOACTIVATE); SetWindowPos(b,note,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE); SetLayeredWindowAttributes(note,0,190,2); Pump(1500);
  Console.WriteLine($"P3 border pixels: left {Pix(290,450):X6} right {Pix(709,450):X6}"); if(a.Length>0) Pump(60000);
 }
}
