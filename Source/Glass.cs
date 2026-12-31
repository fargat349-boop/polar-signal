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
 static string root=AppContext.BaseDirectory,app=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PolarSignal");
 static string cfg=>Path.Combine(app,"settings.json");static string feed=>Path.Combine(app,"weather.json");
 static CultureInfo ru=CultureInfo.GetCultureInfo("ru-RU");static bool fahrenheit;static DateTime fetched;static string condition="",temperature="",symbol="";
 static string LogPath=>Path.Combine(app,"Polar.log");
 static void Log(string msg){try{File.AppendAllText(LogPath,DateTime.Now.ToString("s")+" "+msg+"\r\n");}catch{}}
 static void ReadWeather(){
  using var doc=JsonDocument.Parse(File.ReadAllBytes(feed)); var d=doc.RootElement;
  using var location=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Defaults","city.json")));var loc=location.RootElement;var point=loc.GetProperty("Lat").GetDouble().ToString("F2",CultureInfo.InvariantCulture)+","+loc.GetProperty("Lon").GetDouble().ToString("F2",CultureInfo.InvariantCulture);if(!d.TryGetProperty("City",out var area)||area.GetString()!=cityName||d.GetProperty("Point").GetString()!=point||d.GetProperty("Unit").GetString()!="°C")throw new InvalidDataException();double temp=d.GetProperty("Temp").GetDouble();var date=d.GetProperty("Fetched").GetDateTime().ToUniversalTime();
  if(temp < -95||temp>70||date.Year<2020)throw new InvalidDataException();
  fetched=date;symbol=d.GetProperty("Symbol").GetString().ToLowerInvariant();
  lastC=temp;temperature=Degrees(temp);
  condition=symbol switch{"sun" or "clear" or "moon"=>"Ясно","cloud" or "cloudy" or "overcast"=>"Облачно","part" or "partly" or "partlycloudy" or "few" or "suncloud"=>"Малооблачно","snow"=>"Снег","rain"=>"Дождь","fog" or "mist"=>"Туман","storm" or "thunder"=>"Гроза","sleet"=>"Мокрый снег","drizzle"=>"Морось","wind"=>"Ветер",_=>"Погода"};
  if(DateTime.UtcNow-fetched>TimeSpan.FromMinutes(90))condition="Данные "+date.ToLocalTime().ToString("HH:mm");
 }
 static Brush Col(string he){return (Brush)new BrushConverter().ConvertFromString(he);}
 static void Place(Canvas c,FrameworkElement obj,double l,double t){Canvas.SetLeft(obj,l);Canvas.SetTop(obj,t);c.Children.Add(obj);}
 static Canvas Panel(int w,int h,string asset){
   var c=new Canvas{Width=w,Height=h};var pic=new BitmapImage(new Uri(Path.Combine(root,"Profile",asset+".png")));
   if(pic.PixelWidth!=w||pic.PixelHeight!=h)throw new Exception("Skin");
   Place(c,new Image{Source=pic,Width=w,Height=h,IsHitTestVisible=false},0,0);return c;
 }
 static void Txt(Canvas c,string s,double x,double y,double w,double h,double px,string color="#F1FBFF",int weight=400,bool left=false){
   var t=new TextBlock{Text=s,FontFamily=new FontFamily("Segoe UI"),FontWeight=FontWeight.FromOpenTypeWeight(weight),FontSize=px,Foreground=Col(color),TextAlignment=left?TextAlignment.Left:TextAlignment.Center,TextWrapping=TextWrapping.NoWrap};
   t.Measure(new Size(999,999));if(t.DesiredSize.Width>w)t.FontSize*=w/t.DesiredSize.Width;
   Place(c,new Border{Width=w,Height=h,Child=t,IsHitTestVisible=false},x,y+(h-t.DesiredSize.Height)*.5);
 }
 static void Disk(Canvas c,double x,double y,double r,string color){Place(c,new System.Windows.Shapes.Ellipse{Width=r*2,Height=r*2,Fill=Col(color)},x-r,y-r);}

 static bool seconds,twelve,showDate=true;
 static string font="Segoe UI";
 static readonly string[] kinds={"clock","cal","wea"},titles={"PolarClockPS","PolarCalendarPS","PolarWeatherPS"};
 static readonly double[] sx={72,378,69},sy={60,78,336},sw={264,347,270},sh={264,352,94};
 static readonly Window[] wins=new Window[3];

 static readonly double[] zoom={.67,.67,.67};
 static readonly int[] xx=new int[3],yy=new int[3];
 static readonly string[] drawn={"","",""};

 static int liveSamples;
 static string TimeText(DateTime dt)=>dt.ToString((twelve?"hh":"HH")+":mm"+(seconds?":ss":""),CultureInfo.InvariantCulture);
 static string Meridiem(DateTime dt)=>twelve?dt.ToString("tt",CultureInfo.InvariantCulture):"";
 static string Degrees(double temp)=>Math.Round(fahrenheit?temp*1.8+32:temp,MidpointRounding.AwayFromZero).ToString("0",ru).Replace("-","−")+" °"+(fahrenheit?"F":"C");
 static (FontFamily,FontWeight) FontFor(string name)=>(new FontFamily(name),FontWeights.Light);
 static void ClockText(Canvas c,DateTime dt){
  var family=FontFor(font);
  var t=new TextBlock{Text=TimeText(dt),FontFamily=family.Item1,FontWeight=family.Item2,FontSize=seconds?51:76,Foreground=Col("#F5FDFF"),IsHitTestVisible=false};
  var v=new Viewbox{Child=t,Width=seconds?207:191,Height=seconds?74:94,Stretch=Stretch.Uniform,IsHitTestVisible=false};
  Place(c,v,204-v.Width/2,(showDate?173:192)-v.Height/2);
  if(twelve)Txt(c,Meridiem(dt),149,92,110,38,24,"#90F8DC",600);
 }
 static double? lastC;
 static Canvas Part(int i,DateTime dt){
  var content=Face(dt,i);double z=zoom[i];
  var outer=new Canvas{Width=Math.Ceiling((sw[i]+58)*z),Height=Math.Ceiling((sh[i]+63)*z),ClipToBounds=true};
  content.RenderTransform=new ScaleTransform(z,z);
  RenderOptions.SetBitmapScalingMode(content,BitmapScalingMode.HighQuality);
  Place(outer,content,(29-sx[i])*z,(29-sy[i])*z);AttachDrag(outer,i);return outer;
 }
 static string VisibleText(DependencyObject node){
  if(node is TextBlock t)return t.Text;
  var r=new List<string>();for(int j=0;j<VisualTreeHelper.GetChildrenCount(node);j++){string item=VisibleText(VisualTreeHelper.GetChild(node,j));if(item!="")r.Add(item);}
  return string.Join(" ",r);
 }
 static int draggingWidget=-1;
 static void Present(DateTime now,bool changed){
  for(int i=0;i<3;i++){
   if(draggingWidget==i)continue;
   var w=wins[i];
   if(!opt.Shown[i]){if(w!=null&&w.IsVisible)w.Hide();drawn[i]="";continue;}
   string key=i==0?now.ToString(seconds?"yyyyMMddHHmmss":"yyyyMMddHHmm"):i==1?now.ToString("yyyyMMdd"):temperature+condition+(now.Hour>=7&&now.Hour<19);
   if(changed||key!=drawn[i]){
    var scene=Part(i,now);
    if(w==null){w=wins[i]=Screen(scene,xx[i],yy[i],true,titles[i]);}
    else{w.Width=scene.Width;w.Height=scene.Height;w.Left=xx[i];w.Top=yy[i];w.Content=scene;}
    w.Opacity=opt.Opacity[i];if(!w.IsVisible){w.Show();Lower(new WindowInteropHelper(w).Handle);}
    if(liveSamples++<6){
     w.UpdateLayout();Log("Rendered "+kinds[i]+" "+VisibleText(scene));
    }
    drawn[i]=key;
   }
  }
 }

 static void Assert(bool ok,string name){if(!ok)throw new Exception("Test "+name);}
 static Canvas Face(DateTime dt,int part=-1){
  var c=Panel(790,500,part<0?"Faces":"Sync"+part);const string mint="#90F8DC";
  if(part<0||part==0){double angle=dt.Minute*2*Math.PI/60;
  var path=new StreamGeometry();using(var dc=path.Open()){
   dc.BeginFigure(new Point(204,68),false,false);
   dc.ArcTo(new Point(204+124*Math.Sin(angle),192-124*Math.Cos(angle)),new Size(124,124),0,angle>Math.PI,SweepDirection.Clockwise,true,false);}
  if(dt.Minute>0)Place(c,new System.Windows.Shapes.Path{Data=path,Stroke=Col(mint),StrokeThickness=3},0,0);
  Disk(c,204+124*Math.Sin(angle),192-124*Math.Cos(angle),6,mint);
  ClockText(c,dt);
  if(showDate)Txt(c,(dt.ToString("ddd",ru)+"  "+dt.Day+" "+dt.ToString("MMM",ru).TrimEnd('.')).ToUpper(ru),110,218,188,33,19,"#DBEFF6",600);
  }if(part<0||part==1){Txt(c,ru.TextInfo.ToTitleCase(ru.DateTimeFormat.MonthNames[dt.Month-1]),404,91,201,40,28,"#F4FBFF",600,true);
  Txt(c,dt.Year.ToString(),635,95,68,35,23,"#D7EDF2");
  Place(c,new Border{Width=299,Height=1.5,Background=Col("#66ACD5E4")},402,140);
  int offset=((int)new DateTime(dt.Year,dt.Month,1).DayOfWeek+6)%7,total=DateTime.DaysInMonth(dt.Year,dt.Month); int rows=(total+offset+6)/7;
  for(int j=0;j<7;j++)Txt(c,new[]{"ПН","ВТ","СР","ЧТ","ПТ","СБ","ВС"}[j],530.5+(j-3)*43.8,151,42,27,17,j>4?mint:"#D0E7EE",600);
  for(int n=1;n<=total;n++){
    int k=n+offset-1,j=k%7;double x=551.5+(j-3)*43.8,y=(rows==6?200:205)+(k/7)*(rows==6?38.5:46.5);
    if(n==dt.Day)Disk(c,x,y,rows==6?17:20,mint);
    Txt(c,n.ToString(),x-21,y-17,42,34,rows==6?22:24,n==dt.Day?"#062D37":j>4?"#ACFFEE":"#F3FDFF",n==dt.Day?600:400);
  }
  }if(part<0||part==2){bool clear=condition=="Ясно";string glyph=clear?(dt.Hour<7||dt.Hour>=19?"☽":"☀"):condition.Contains("нег")?"❄":condition=="Дождь"?"☂":"☁";
  Txt(c,glyph,80,338,70,83,56,clear?"#FFD29D":"#D7F4FF");
  Txt(c,temperature==""?"—":temperature,159,339,166,47,35,"#F0FCFF",600,true);
  Txt(c,condition==""?"Нет данных":condition,161,384,165,33,19,"#D9F3F8",400,true);}return c;
 }
 static Canvas Shrink(Canvas inner,double scale){
  var outer=new Canvas{Width=Math.Ceiling(inner.Width*scale),Height=Math.Ceiling(inner.Height*scale)};
  inner.RenderTransform=new ScaleTransform(scale,scale);
  RenderOptions.SetBitmapScalingMode(inner,BitmapScalingMode.HighQuality);
  Place(outer,inner,0,0);return outer;
 }
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,int flags);
 [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr w,int n);
 [DllImport("user32.dll")]static extern int SetWindowLongW(IntPtr w,int n,int v);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr w);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr w,int cmd);
 [DllImport("user32.dll")]static extern IntPtr FindWindowW(string cls,string title);
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr c);
 static void Lower(IntPtr h){
   var desk=FindWindowW("Progman",null);var prev=GetWindow(desk,3);if(prev!=h)SetWindowPos(h,prev==IntPtr.Zero?(IntPtr)1:prev,0,0,0,0,19);
 }
 static void AttachDrag(Canvas root,int i){
  root.Background=Brushes.Transparent;root.Cursor=Cursors.SizeAll;
  Window w=null;bool dragging=false;double left0=0,top0=0;Point p0=new Point();double sx=1,sy=1;
  void End(bool save){
   if(!dragging)return;dragging=false;draggingWidget=-1;
   if(root.IsMouseCaptured)root.ReleaseMouseCapture();
   if(save&&w!=null){try{int nx=(int)Math.Round(w.Left),ny=(int)Math.Round(w.Top);if(nx!=opt.X[i]||ny!=opt.Y[i]){opt.X[i]=nx;opt.Y[i]=ny;SyncPosition(i);Commit();}}catch(Exception ex){Notify("Перемещение",ex.Message);}}
   w=null;
  }
  root.MouseLeftButtonDown+=(s,e)=>{
   if(e.ButtonState!=MouseButtonState.Pressed||dragging)return;
   w=Window.GetWindow(root);if(w==null)return;
   dragging=true;draggingWidget=i;e.Handled=true;
   left0=w.Left;top0=w.Top;p0=w.PointToScreen(e.GetPosition(w));var dpi=VisualTreeHelper.GetDpi(w);sx=dpi.DpiScaleX;sy=dpi.DpiScaleY;
   root.CaptureMouse();
  };
  root.MouseMove+=(s,e)=>{
   if(!dragging||w==null)return;
   if(e.LeftButton!=MouseButtonState.Pressed){End(true);return;}
   var cp=w.PointToScreen(e.GetPosition(w));double dx=(cp.X-p0.X)/sx,dy=(cp.Y-p0.Y)/sy;
   var wa=Forms.Screen.FromPoint(new System.Drawing.Point((int)cp.X,(int)cp.Y)).WorkingArea;
   w.Left=Math.Max(wa.Left/sx-30,Math.Min(wa.Right/sx-31,left0+dx));
   w.Top=Math.Max(wa.Top/sy-30,Math.Min(wa.Bottom/sy-31,top0+dy));
   e.Handled=true;
  };
  root.MouseLeftButtonUp+=(s,e)=>{if(dragging){e.Handled=true;End(true);}};
  root.LostMouseCapture+=(s,e)=>{if(dragging)End(true);};
  root.MouseRightButtonUp+=(s,e)=>{e.Handled=true;Settings(i);};
 }
 static Window Screen(Canvas scene,int x,int y,bool click,string title="PolarSignalTime"){
   var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,ShowInTaskbar=false,Focusable=false,Width=scene.Width,Height=scene.Height,Content=scene,Left=x,Top=y,Title=title};
   var h=new WindowInteropHelper(w).EnsureHandle();
   SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x08000080|(click?0:32));
   if(click)HwndSource.FromHwnd(h).AddHook((IntPtr wh,int msg,IntPtr wp,IntPtr lp,ref bool handled)=>{if(msg==0x21){beforeMouse=GetForegroundWindow();beforeTime=Environment.TickCount64;handled=true;return (IntPtr)3;}return IntPtr.Zero;});
   w.Show();Lower(h);return w;
 }
 static void Verify(Canvas scene,string name){
  scene.Measure(new Size(scene.Width,scene.Height));scene.Arrange(new Rect(0,0,scene.Width,scene.Height));scene.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)scene.Width,(int)scene.Height,96,96,PixelFormats.Pbgra32);bmp.Render(scene);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var fs=File.Open(Path.Combine(app,name+".png"),FileMode.CreateNew);enc.Save(fs);
 }
}
