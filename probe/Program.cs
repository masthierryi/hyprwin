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
 static List<object> keep=[];
 [DllImport("user32.dll")] static extern nint SendMessageTimeoutW(nint h,uint m,nint w,nint l,uint f,uint t,out nint r);
 [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(nint h, ref RECT m);
 [StructLayout(LayoutKind.Sequential)] struct ACC { public int State, Flags, Color, Anim; }
 [StructLayout(LayoutKind.Sequential)] struct WCA { public int A; public nint D; public int S; }
 [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(nint h, ref WCA d);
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
  nint exp=Main_("explorer.exe","C:\\Windows"); SetWindowPos(exp,0,100,60,800,600,SWP_NOACTIVATE);
  Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1);
  fixed(char* im="ImmersiveColorSet") SendMessageTimeoutW(0xffff,0x1A,0,(nint)im,2,2000,out _);
  RegisterClass("Probe",proc);
  // P3 / P4 composition
  Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new DQ{Size=12,Thread=2,Apt=2},out _));
  var c=new Compositor(); nint unk=((IWinRTObject)c).NativeObject.ThisPtr; var iid=new Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"); Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unk,in iid,out nint interop));
  DesktopWindowTarget Target(nint h){ nint raw; Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint,nint,int,nint*,int>)(*(void***)interop)[3])(interop,h,0,&raw)); return DesktopWindowTarget.FromAbi(raw); }
  nint Make(uint ex,int x,int y,int w,int h){ return CreateWindowEx(ex|WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,"Probe","",WS_POPUP,x,y,w,h,0,0,GetModuleHandle(0),0); }

  void Host(nint h){ int one=1; Console.WriteLine($"host attr {DwmSetWindowAttribute(h,17,ref one,4):X}"); var tg=Target(h); keep.Add(tg); var v=c.CreateSpriteVisual(); v.Size=new Vector2(170,200); v.Brush=c.CreateHostBackdropBrush(); tg.Root=v; }
  nint h1=Make(0x00200000,120,300,170,200); Host(h1);
  nint h2=Make(0,300,300,170,200); { var mg=new RECT{Left=-1,Top=-1,Right=-1,Bottom=-1}; DwmExtendFrameIntoClientArea(h2,ref mg); int v=3; Console.WriteLine($"sysbackdrop {DwmSetWindowAttribute(h2,38,ref v,4):X}"); DefWindowProc(h2,0x86,1,0); }
  void Accent(nint h,int st){ var a=new ACC{State=st,Flags=2,Color=unchecked((int)0x40202020)}; var d=new WCA{A=19,D=(nint)(&a),S=sizeof(ACC)}; Console.WriteLine($"accent {st} {SetWindowCompositionAttribute(h,ref d)}"); }
  nint h3=Make(0,480,300,170,200); Accent(h3,3);
  nint h4=Make(0,660,300,170,200); Accent(h4,4);
  foreach(var h in new[]{h1,h2,h3,h4}){ ShowWindow(h,SW_SHOWNOACTIVATE); SetWindowPos(h,-1,0,0,0,0,SWP_NOMOVE|SWP_NOSIZE|SWP_NOACTIVATE); }
  Pump(60000);
 }
}
