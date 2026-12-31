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

 static Process engine;
 static Process Engine(string arg)=>Process.Start(new ProcessStartInfo(Path.Combine(root,"Sky.exe"),arg){CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=app});
 static void Test(bool online){
  Assert(layout.items.Count==12,"defaults");var edPath=Path.Combine(Environment.CurrentDirectory,"EditorData","panel.json");if(File.Exists(edPath)){var savedLayout=layout;layout=ParsePanel(File.ReadAllText(edPath));Assert(layout.items.Count==15&&Identify(layout.items[0])==1&&layout.items.Skip(12).All(e=>e.target.StartsWith("widget:")),"editor input");page=1;Verify(Shrink(Dock(),.75),"EditorWidgets");Assert(minis.Count==3,"live mini");page=0;layout=savedLayout;Log("Editor import passed");}
  Assert(defaults.items.All(e=>!string.IsNullOrWhiteSpace(e.target)&&File.Exists(Full(e.icon))),"paths");
  var dock=Shrink(Dock(),.75);Verify(dock,"Panel");
  Magnify(art,194+112*4+22,false);Verify(dock,"Hover");Magnify(art,double.NaN,false);
  for(int j=0;j<12;j++)foreach(double dx in new double[]{-47,0,47})foreach(double dy in new double[]{-48,0,48})
    Assert((VisualTreeHelper.HitTest(dock,new Point((194+112*j+22*(j/4)+dx)*.75,(160+dy)*.75))?.VisualHit as Border)?.Tag is int v&&v==j,"hit");
  Log("12 кнопок, 108 точек");
  MenuTest();LaunchpadTest();TaskTest();IndicatorTest();
  var date=new DateTime(2026,12,28,0,12,34);Assert(TimeText(date)=="00:12:34"&&!fahrenheit,"defaults");
  Verify(Shrink(Face(date),.67),"Widgets");Verify(Part(1,new DateTime(2026,3,31)),"SixWeeks");
  for(int n=0;n<9;n++){
    var settings=Settings(n,true);var view=(FrameworkElement)settings.Content;view.Measure(new Size(710,590));view.Arrange(new Rect(0,0,710,590));view.UpdateLayout();
    if(n==0){var c=new Canvas{Width=710,Height=590,Background=Col("#0B1C2A")};settings.Content=null;Place(c,view,0,0);view.Margin=new Thickness(18);view.Width=674;view.Height=554;Verify(c,"Settings");}
    settings.Close();
    if(n>=3)Verify(Small(n),"Widget"+n);
  }
  Log("9 виджетов и страниц настроек");
  foreach(bool b in new[]{true,false}){opt.AmPm=b;opt.Fahrenheit=b;opt.Seconds=!b;Commit();Load();
    Assert(TimeText(date)==(b?"12:12":"00:12:34")&&Meridiem(date)==(b?"AM":"")&&Meridiem(date.AddHours(12))==(b?"PM":"")&&Degrees(-15.2)==(b?"5 °F":"−15 °C"),"time/weather");}
  Assert(lastC.HasValue,"cache");
  SetStartup(true);Assert(Startup(),"login link");SetStartup(false);Assert(!Startup(),"disable link");
  Log("Автозапуск в изолированной папке, часы и кеш");
  var orig=File.ReadAllText(PanelFile);
  Atomic(PanelFile,"{\"version\":1,\"items\":[]}");UpdatePanel(true);Assert(layout.items.Count==0,"empty");Verify(Shrink(Dock(),.75),"Empty");
  foreach(string k in new[]{"clock","calendar","weather"})layout.items.Add(new Entry{id=k,target="widget:"+k,label=k});
  layout.items.AddRange(defaults.items);Atomic(PanelFile,JsonSerializer.Serialize(layout,json));UpdatePanel(true);Assert(layout.items.Count==15,"custom items");Verify(Shrink(Dock(),.75),"Mini");Assert(minis.Count==3,"minis");
  page=1;Verify(Shrink(Dock(),.75),"More");page=0;Atomic(PanelFile,orig);UpdatePanel(true);
  if(online){SynchronizationContext.SetSynchronizationContext(null);Fetch(true).GetAwaiter().GetResult();Log("Сеть "+(DateTime.UtcNow-fetched<TimeSpan.FromMinutes(2)));}
  Log("SELFTEST OK");
 }
 [STAThread] static int Main(string[] args){
  testing=args.Contains("--test")||args.Contains("--online-test");
  if(testing)app=Path.Combine(Environment.CurrentDirectory,"Proof-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
  bool login=args.Contains("--login"),activate=args.Contains("--activate");
  try{
   SetProcessDpiAwarenessContext((IntPtr)(-4));
   if(!testing&&!File.Exists(Path.Combine(app,"active.flag"))&&!activate){if(!login)MessageBox.Show("Автономный рабочий стол подготовлен. Сначала завершите переключение систем.","Полярный сигнал");return 20;}
   using var mutex=new Mutex(true,@"Local\PolarSignal.Desktop"+(testing?"Tests":""),out bool created);
   if(!created)return 0;using var shutdown=new EventWaitHandle(false,EventResetMode.ManualReset,testing?@"Local\PolarSignal.Test.Stop":@"Local\PolarSignal.Desktop.Stop");
   var wpf=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
   Load();
   if(testing){Test(args.Contains("--online-test"));return 0;}
   if(login)Thread.Sleep(4500);
   using(var inspect=Engine("--inspect")){if(!inspect.WaitForExit(3500)||inspect.ExitCode==3){Log("Остановлено: слой рабочего стола занят");return 21;}}
   PauseFlag();
   engine=Engine(Environment.ProcessId.ToString());
   if(engine.WaitForExit(1300)){Log("Не удалось запустить обои "+engine.ExitCode);return 22;}
   if(activate&&!File.Exists(Path.Combine(app,"active.flag")))File.WriteAllText(Path.Combine(app,"active.flag"),"active");
   Present(DateTime.Now,true);shelf=Screen(Shrink(Dock(),.75),656,1180,true);UpdateExtras(true);
   if(opt.ShowBar)StartBar();
   Tray();ready=true;if(activate)SetStartup(true);
   wpf.DispatcherUnhandledException+=(o,e)=>{Log("Ошибка интерфейса "+e.Exception.GetType().Name);e.Handled=true;};
   var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};int count=0;
   tick.Tick+=(s,e)=>{
    if(shutdown.WaitOne(0)){wpf.Shutdown();return;}if(engine.HasExited){Log("Движок завершился "+engine.ExitCode);wpf.Shutdown();return;}
    var now=DateTime.Now;Present(now,false);MiniTick(now);MeterTick();IndicatorTick();MenuTick(now);
    if(++count%5==1){
     try{UpdatePanel();}catch(Exception ex){if(count%100==1)Log("Панель "+ex.GetType().Name);}
     if(systemText!=null&&opt.Shown[5])systemText.Text=Metrics();
     if(!getting&&DateTime.UtcNow>=nextFeed)_=Fetch();
     foreach(var w in wins.Concat(extra).Append(shelf))if(w!=null&&w.IsVisible&&w.WindowState==WindowState.Minimized){w.WindowState=WindowState.Normal;Lower(new WindowInteropHelper(w).Handle);}
    }
   };tick.Start();using var ok=new EventWaitHandle(true,EventResetMode.ManualReset,@"Local\PolarSignal.Desktop.Ready");Log("Готово");wpf.Run();return 0;
  }catch(Exception e){Log(e.ToString());return 2;}
  finally{
   UnregisterBar();
   if(tray!=null){tray.Visible=false;tray.Dispose();}
   if(engine!=null&&!engine.HasExited){try{using var ev=EventWaitHandle.OpenExisting(@"Local\PSDeskEngineStop");ev.Set();engine.WaitForExit(4000);}catch{}}
  }
 }
}