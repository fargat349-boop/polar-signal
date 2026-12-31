using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Input;
using System.Diagnostics;
using System.Threading;
using System.Text.Json;
using System.Text;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using System.Net.Http;
using System.Text.Json.Serialization;
partial class Polar {
 [DllImport("user32.dll")]static extern bool GetCursorPos(out CursorPoint p);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int vk);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterWindowMessage(string name);
 [DllImport("shell32.dll")]static extern UIntPtr SHAppBarMessage(uint msg,ref AppBarData data);
 struct CursorPoint{public int X,Y;}
 [StructLayout(LayoutKind.Sequential)]struct AppBarRect{public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)]struct AppBarData{public int cbSize;public IntPtr hWnd;public uint uCallbackMessage;public uint uEdge;public AppBarRect rc;public IntPtr lParam;}
 const int BarH=28;
 static Window bar,menuPop;
 static Border barGlassBase,barTint;
 static Image barGlass;
 static ImageSource glassSrc;
 static TextBlock barApp,barClock,barDate,barWeather;
 static Image barAppIcon;
 static StackPanel barRight;
 static int barW,menuX,menuY,menuW,menuH;
 static bool barDesktop;
 static IntPtr barFg,barHwnd;
 static uint barMsg;
 static bool barRegistered;
 static DispatcherTimer menuWatch;
 static readonly Dictionary<string,ImageSource> iconCache=new(StringComparer.OrdinalIgnoreCase);
 static ImageSource ExeIcon(string exe){
  try{
   using var ico=System.Drawing.Icon.ExtractAssociatedIcon(exe);if(ico==null)return null;
   var src=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;
  }catch{return null;}
 }
 static ImageSource IconFor(string exe){
  if(string.IsNullOrEmpty(exe))return null;
  if(!iconCache.TryGetValue(exe,out var icon)){icon=ExeIcon(exe);iconCache[exe]=icon;}
  return icon;
 }
 static string LabelOf(Entry e)=>string.IsNullOrWhiteSpace(e.label)?Path.GetFileNameWithoutExtension(e.target):e.label;
 static string AppLabel(string exe,string cls,string title){
  if(cls=="Progman"||cls=="WorkerW"||cls=="Shell_TrayWnd")return "Рабочий стол";
  if(string.IsNullOrEmpty(exe))return string.IsNullOrEmpty(title)?"Рабочий стол":title;
  for(int i=0;i<12;i++)if(Match(i,exe,cls,title))return defaults.items[i].label;
  foreach(var e in layout.items){string k=CustomKey(e);if(k!=null&&k.Substring(4).Equals(exe,StringComparison.OrdinalIgnoreCase))return LabelOf(e);}
  try{var d=FileVersionInfo.GetVersionInfo(exe).FileDescription;if(!string.IsNullOrWhiteSpace(d))return d.Trim();}catch{}
  return Path.GetFileNameWithoutExtension(exe);
 }
 static void UpdateBarApp(IntPtr fg){
  if(barApp==null)return;
  IntPtr root=fg==IntPtr.Zero?IntPtr.Zero:GetAncestor(fg,2);if(root!=IntPtr.Zero)fg=root;
  string name="Рабочий стол",exe=null,iconExe=null;
  if(fg!=IntPtr.Zero){
   string cls=ClassOf(fg),title=GetTitle(fg);exe=Exe(fg);
   name=AppLabel(exe,cls,title);
   barDesktop=name=="Рабочий стол";
   iconExe=exe==""?null:exe;
   if(barDesktop)iconExe=Launcher;
  }else barDesktop=true;
  if(barApp.Text!=name)barApp.Text=name;
  if(barAppIcon!=null){
   var icon=IconFor(iconExe);
   if(icon==null)barAppIcon.Visibility=Visibility.Collapsed;
   else{barAppIcon.Source=icon;barAppIcon.Visibility=Visibility.Visible;}
  }
 }
 static string BarWeatherText(DateTime now){
  bool clear=condition=="Ясно";
  string glyph=clear?(now.Hour<7||now.Hour>=19?"☽":"☀"):condition.Contains("нег")?"❄":condition=="Дождь"?"☂":"☁";
  return glyph+"  "+(temperature==""?"—":temperature);
 }
 static string BarDateText(DateTime now){
  string d=ru.DateTimeFormat.GetAbbreviatedDayName(now.DayOfWeek);
  string m=ru.DateTimeFormat.GetAbbreviatedMonthName(now.Month).TrimEnd('.');
  return char.ToUpper(d[0],ru)+d.Substring(1)+", "+now.Day+" "+m+".";
 }
 static string BarClockText(DateTime now)=>TimeText(now)+(twelve?" "+Meridiem(now):"");
 static void AlignBarRight(){
  if(barRight==null)return;
  barRight.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
  Canvas.SetLeft(barRight,Math.Max(0,barW-barRight.DesiredSize.Width-16));
 }
 static void SetBarTexts(DateTime now){
  if(barClock==null)return;
  string clock=BarClockText(now);if(barClock.Text!=clock)barClock.Text=clock;
  string date=BarDateText(now);if(barDate.Text!=date)barDate.Text=date;
  string weather=BarWeatherText(now);if(barWeather.Text!=weather)barWeather.Text=weather;
  AlignBarRight();
 }
 static Canvas MenuBarScene(int w,DateTime now){
  barW=w;
  var c=new Canvas{Width=w,Height=BarH};
  barGlassBase=new Border{Width=w,Height=BarH,Background=new LinearGradientBrush(Color.FromArgb(0xF0,0x12,0x28,0x3C),Color.FromArgb(0xF4,0x0A,0x1A,0x2A),90)};
  Place(c,barGlassBase,0,0);
  barGlass=new Image{Width=w,Height=BarH,Stretch=Stretch.Fill,IsHitTestVisible=false};
  RenderOptions.SetBitmapScalingMode(barGlass,BitmapScalingMode.Linear);
  barGlass.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=10,KernelType=System.Windows.Media.Effects.KernelType.Gaussian,RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
  if(glassSrc!=null)barGlass.Source=glassSrc;
  Place(c,barGlass,0,0);
  barTint=new Border{Width=w,Height=BarH,IsHitTestVisible=false,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Col("#26FFFFFF"),Background=new LinearGradientBrush(Color.FromArgb(glassSrc!=null?(byte)0x4D:(byte)0x00,0x0A,0x16,0x24),Color.FromArgb(glassSrc!=null?(byte)0x5C:(byte)0x00,0x06,0x10,0x1C),90)};
  Place(c,barTint,0,0);
  var left=new StackPanel{Orientation=Orientation.Horizontal,Height=BarH};
  Place(c,left,8,0);
  var logo=new StackPanel{Orientation=Orientation.Horizontal};
  var logoIcon=IconFor(Launcher);
  if(logoIcon!=null)logo.Children.Add(new Image{Source=logoIcon,Width=16,Height=16,VerticalAlignment=VerticalAlignment.Center});
  else logo.Children.Add(new TextBlock{Text="П",Foreground=Col("#F3FAFF"),FontSize=13.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
  var app=new StackPanel{Orientation=Orientation.Horizontal};
  barAppIcon=null;
  barApp=new TextBlock{Text="Рабочий стол",Foreground=Col("#F5FBFF"),FontSize=13.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  app.Children.Add(barApp);
  Border MenuButton(FrameworkElement content,Action click){
   var b=new Border{CornerRadius=new CornerRadius(5),Padding=new Thickness(7,3,7,3),Background=Brushes.Transparent,Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,Child=content};
   b.MouseEnter+=(s,e)=>b.Background=Col("#2BFFFFFF");
   b.MouseLeave+=(s,e)=>b.Background=Brushes.Transparent;
   b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;click();};
   return b;
  }
  Border menuButton=null,appButton=null;
  appButton=MenuButton(app,()=>{
   if(barDesktop)return;
   var h=GetForegroundWindow();
   if(h==IntPtr.Zero)return;
   var p=appButton.TranslatePoint(new Point(0,appButton.ActualHeight),c);
   var o=bar.PointToScreen(new Point(p.X,p.Y));
   ShowMenu((int)o.X,(int)o.Y,new (string,Action,bool)[]{
    ("Свернуть",()=>{if(IsWindow(h))ShowWindowAsync(h,6);},false),
    ("Развернуть",()=>{if(IsWindow(h))ShowWindowAsync(h,3);},false),
    (null,null,false),
    ("Закрыть окно",()=>{if(IsWindow(h))PostMessage(h,0x0010,IntPtr.Zero,IntPtr.Zero);},false)
   });
  });
  menuButton=MenuButton(logo,()=>{
   var p=menuButton.TranslatePoint(new Point(0,menuButton.ActualHeight),c);
   var o=bar.PointToScreen(new Point(p.X,p.Y));
   ShowMenu((int)o.X,(int)o.Y,new (string,Action,bool)[]{
    ("Настройки…",()=>Settings(),false),
    ("Редактор панели…",()=>EditPanel(),false),
    (null,null,false),
    ("Пауза обоев",()=>{opt.Pause=!opt.Pause;Commit();},opt.Pause),
    ("Автозапуск при входе",()=>{try{SetStartup(!Startup());}catch(Exception ex){Notify("Автозапуск",ex.Message);}},Startup()),
    (null,null,false),
    ("Выход",()=>Application.Current.Shutdown(),false)
   });
  });
  left.Children.Add(menuButton);
  left.Children.Add(appButton);
  barRight=new StackPanel{Orientation=Orientation.Horizontal,Height=BarH};
  barWeather=new TextBlock{Text="",Foreground=Col("#E4F3FA"),FontSize=13,VerticalAlignment=VerticalAlignment.Center};
  barDate=new TextBlock{Text="",Foreground=Col("#D6EAF2"),FontSize=13,VerticalAlignment=VerticalAlignment.Center};
  barClock=new TextBlock{Text="",Foreground=Col("#F7FCFF"),FontSize=13,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  var spot=new Canvas{Width=15,Height=15};
  Place(spot,new System.Windows.Shapes.Ellipse{Width=8.6,Height=8.6,Stroke=Col("#F2FFFFFF"),StrokeThickness=1.5},0.6,0.6);
  spot.Children.Add(new System.Windows.Shapes.Line{X1=8.3,Y1=8.3,X2=12.6,Y2=12.6,Stroke=Col("#F2FFFFFF"),StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
  barRight.Children.Add(barWeather);barRight.Children.Add(new Border{Width=14});barRight.Children.Add(barDate);barRight.Children.Add(new Border{Width=10});barRight.Children.Add(MenuButton(spot,()=>OpenLaunchpad()));barRight.Children.Add(new Border{Width=6});barRight.Children.Add(barClock);
  Place(c,barRight,0,0);
  SetBarTexts(now);
  return c;
 }
 static void MenuTick(DateTime now){
  if(barClock==null)return;
  SetBarTexts(now);
  IntPtr fg=GetForegroundWindow();
  if(fg!=barFg){if(menuPop!=null)CloseMenu();barFg=fg;UpdateBarApp(fg);}
 }
 static Window TopScreen(Canvas scene,int x,int y,string title,bool show=true){
  var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,Focusable=false,Width=scene.Width,Height=scene.Height,Content=scene,Left=x,Top=y,Title=title,Topmost=true};
  var h=new WindowInteropHelper(w).EnsureHandle();
  SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x08000080);
  HwndSource.FromHwnd(h).AddHook((IntPtr wh,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{if(msg==0x21){handled=true;return (IntPtr)3;}return IntPtr.Zero;});
  if(show)w.Show();return w;
 }
 static ImageSource CaptureGlass(int x,int y,int w,int h){
  try{
   using var full=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
   using(var g=System.Drawing.Graphics.FromImage(full))g.CopyFromScreen(x,y,0,0,new System.Drawing.Size(w,h));
   int sw=Math.Max(32,w/32),sh=Math.Max(2,h/3);
   using var small=new System.Drawing.Bitmap(sw,sh,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
   using(var g=System.Drawing.Graphics.FromImage(small)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;g.DrawImage(full,0,0,sw,sh);}
   IntPtr hb=small.GetHbitmap();try{var src=Imaging.CreateBitmapSourceFromHBitmap(hb,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;}finally{DeleteObject(hb);}
  }catch{return null;}
 }
 static void ApplyGlass(ImageSource g){
  glassSrc=g;
  if(barGlass!=null)barGlass.Source=g;
  if(barTint!=null)barTint.Background=new LinearGradientBrush(Color.FromArgb(0x4D,0x0A,0x16,0x24),Color.FromArgb(0x5C,0x06,0x10,0x1C),90);
 }
 static void BarReserve(){
  if(barHwnd==IntPtr.Zero)return;
  var area=Forms.Screen.PrimaryScreen.Bounds;
  var abd=new AppBarData{cbSize=Marshal.SizeOf<AppBarData>(),hWnd=barHwnd,uCallbackMessage=barMsg,uEdge=1,rc=new AppBarRect{left=area.Left,top=area.Top,right=area.Right,bottom=area.Top+BarH}};
  SHAppBarMessage(2,ref abd);
  abd.rc.top=area.Top;abd.rc.bottom=area.Top+BarH;abd.rc.left=area.Left;abd.rc.right=area.Right;
  SHAppBarMessage(3,ref abd);
 }
 static void RegisterBar(){
  try{
   if(bar==null)return;
   if(barHwnd==IntPtr.Zero){
    barHwnd=new WindowInteropHelper(bar).Handle;if(barHwnd==IntPtr.Zero)return;
    if(barMsg==0)barMsg=RegisterWindowMessage("PolarSignalBarAppBar");
    HwndSource.FromHwnd(barHwnd)?.AddHook((IntPtr wh,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{if(barMsg!=0&&msg==(int)barMsg&&(long)wp==1)BarReserve();return IntPtr.Zero;});
   }
   if(!barRegistered){var abd=new AppBarData{cbSize=Marshal.SizeOf<AppBarData>(),hWnd=barHwnd,uCallbackMessage=barMsg};SHAppBarMessage(0,ref abd);barRegistered=true;}
   BarReserve();
  }catch(Exception ex){Log("AppBar "+ex.GetType().Name);}
 }
 static void UnregisterBar(){
  try{
   if(barRegistered&&barHwnd!=IntPtr.Zero){var abd=new AppBarData{cbSize=Marshal.SizeOf<AppBarData>(),hWnd=barHwnd};SHAppBarMessage(1,ref abd);}
  }catch{}
  barRegistered=false;
 }
 static void StartBar(){
  var area=Forms.Screen.PrimaryScreen.Bounds;
  bar=TopScreen(MenuBarScene(area.Width,DateTime.Now),area.Left,area.Top,"PolarSignalBar",false);
  RegisterBar();
  barFg=GetForegroundWindow();UpdateBarApp(barFg);SetBarTexts(DateTime.Now);
  Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{try{if(lpApps==null)lpApps=BuildLaunchpadApps();}catch(Exception ex){Log("Launchpad "+ex.GetType().Name);}}));
  var reveal=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
  reveal.Tick+=(s,e)=>{
   reveal.Stop();
   try{var g=CaptureGlass(area.Left,area.Top,area.Width,BarH);if(g!=null)ApplyGlass(g);}catch{}
   bar.Show();MenuTick(DateTime.Now);
  };
  reveal.Start();
 }
 static Canvas MenuScene(IReadOnlyList<(string Text,Action Act,bool Check)> items,out int width){
  const double rowH=30,sepH=9,pad=6,minW=232;
  double maxText=0;
  foreach(var it in items){if(it.Text==null)continue;var probe=new TextBlock{Text=it.Text,FontSize=14,FontFamily=new FontFamily("Segoe UI")};probe.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));if(probe.DesiredSize.Width>maxText)maxText=probe.DesiredSize.Width;}
  width=(int)Math.Max(minW,maxText+20+26+2*pad);
  int h=(int)(pad*2);foreach(var it in items)h+=(int)(it.Text==null?sepH:rowH);
  var c=new Canvas{Width=width,Height=h};
  Place(c,new Border{Width=width,Height=h,CornerRadius=new CornerRadius(12),Background=Col("#F5112B3C"),BorderBrush=Col("#91BDE7F7"),BorderThickness=new Thickness(1.3)},0,0);
  double y=pad;
  foreach(var (text,act,check) in items){
   if(text==null){Place(c,new Border{Width=width-24,Height=1,Background=Col("#4CBDE7F7")},12,y+4);y+=sepH;continue;}
   var row=new Border{Width=width-12,Height=rowH,CornerRadius=new CornerRadius(7),Background=Brushes.Transparent,Cursor=Cursors.Hand};
   var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
   sp.Children.Add(new TextBlock{Text=check?"✓":"",Width=18,Foreground=Col("#90F8DC"),FontSize=13.5,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
   sp.Children.Add(new TextBlock{Text=text,Foreground=Col("#ECF7FC"),FontSize=14,VerticalAlignment=VerticalAlignment.Center});
   row.Child=sp;
   var handler=act;var rowRef=row;
   row.MouseEnter+=(s,e)=>rowRef.Background=Col("#3390F8DC");
   row.MouseLeave+=(s,e)=>rowRef.Background=Brushes.Transparent;
   row.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;CloseMenu();try{handler?.Invoke();}catch(Exception ex){Notify("Меню",ex.Message);}};
   Place(c,row,6,y);y+=rowH;
  }
  return c;
 }
 static void CloseMenu(){
  menuWatch?.Stop();menuWatch=null;
  if(menuPop!=null){try{menuPop.Close();}catch{}menuPop=null;}
 }
 static void ShowMenu(int x,int y,IReadOnlyList<(string,Action,bool)> items){
  CloseMenu();
  var scene=MenuScene(items,out int w);
  menuX=x;menuY=y;menuW=w;menuH=(int)scene.Height;
  menuPop=TopScreen(scene,x,y,"PolarSignalMenu");
  GetAsyncKeyState(1);
  int ticks=0;
  menuWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(15)};
  menuWatch.Tick+=(s,e)=>{
   if(menuPop==null){CloseMenu();return;}
   if(++ticks<3)return;
   if((GetAsyncKeyState(1)&0x8001)==0)return;
   if(!GetCursorPos(out var p)||p.X<menuX||p.X>=menuX+menuW||p.Y<menuY||p.Y>=menuY+menuH)CloseMenu();
  };
  menuWatch.Start();
 }
 static void MenuTest(){
  Assert(AppLabel(@"C:\Program Files\Google\Chrome\Application\chrome.exe","Chrome_WidgetWin_1","x")=="Chrome","app chrome");
  Assert(AppLabel("","Progman","")=="Рабочий стол"&&AppLabel("","","")=="Рабочий стол","app desktop");
  var date=new DateTime(2026,12,31,11,26,0);
  var scene=MenuBarScene(1280,date);MenuTick(date);Verify(scene,"MenuBar");
  string all=VisibleText(scene);
  Assert(!all.Contains("Полярный сигнал")&&all.Contains(TimeText(date))&&all.Contains(BarDateText(date))&&all.Contains("дек")&&all.Contains(BarWeatherText(date)),"bar text");
  var items=new List<(string,Action,bool)>{("Настройки…",()=>{},false),("Пауза обоев",()=>{},true),(null,null,false),("Выход",()=>{},false)};
  var popup=MenuScene(items,out int w);Verify(popup,"MenuPopup");
  string pop=VisibleText(popup);
  Assert(pop.Contains("Настройки")&&pop.Contains("✓")&&pop.Contains("Выход")&&popup.Width>=232,"menu popup");
  Log("Строка меню и всплывающие меню");
 }
}
