using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

partial class Polar {
 // The slot belongs to a page. The key belongs to the launcher entry: a default action or a pinned program.
 enum Mark { Closed, Open, Active }
 sealed class Indicator {
  public readonly string Key;
  public Mark State {get; private set;}
  readonly Border wash, dot, line;

  public Indicator(Canvas canvas,double x,string key){
   Key=key;
   wash=new Border{Width=98,Height=118,CornerRadius=new CornerRadius(19),
     Background=new LinearGradientBrush(Color.FromArgb(9,152,255,234),Color.FromArgb(33,144,248,220),90),
     IsHitTestVisible=false,Visibility=Visibility.Collapsed};
   Place(canvas,wash,x-49,106);
   dot=Light(false);line=Light(true);
   Border Light(bool active){
    double w=active?34:7,h=active?5.5:7;
    var lamp=new Border{Width=w,Height=h,CornerRadius=new CornerRadius(h/2),
     Background=Col(active?"#AAFFEC":"#A4DAE8"),IsHitTestVisible=false,Visibility=Visibility.Collapsed,
     Effect=new DropShadowEffect{Color=active?Color.FromRgb(99,255,205):Color.FromRgb(137,227,250),
      BlurRadius=active?11:6,Opacity=active?.84:.58,ShadowDepth=0}};
    Place(canvas,lamp,x-w/2,216-h/2);return lamp;
   }
  }
  public void Set(Mark next){
   if(next==State)return;
   State=next;
   wash.Visibility=line.Visibility=next==Mark.Active?Visibility.Visible:Visibility.Collapsed;
   dot.Visibility=next==Mark.Open?Visibility.Visible:Visibility.Collapsed;
  }
 }
 static readonly List<Indicator> indicators=new();
 static void AddIndicator(Canvas c,double x,Entry e){
  string key=KeyFor(e);
  if(key!=null)indicators.Add(new Indicator(c,x,key));
 }

 // Only the worker that creates a sample writes to its collections.
 sealed class WindowSample {
  public readonly Dictionary<IntPtr,List<string>> Apps=new();
  public readonly HashSet<IntPtr> Explorer=new();
  public long Stamp=Environment.TickCount64;
  public void Add(IntPtr h,string key){
   if(!Apps.TryGetValue(h,out var keys))Apps[h]=keys=new List<string>();
   if(!keys.Contains(key))keys.Add(key);
  }
 }
 static WindowSample ScanWindows(){
  var sample=new WindowSample();
  var targets=CustomExes();
  var paths=new Dictionary<uint,string>();
  EnumWindows((h,unused)=>{
   try{
    if(!IsWindowVisible(h))return true;
    GetWindowThreadProcessId(h,out uint pid);
    if(pid==Environment.ProcessId||!Shape(h))return true;
    string cls=ClassOf(h);
    if(cls=="CabinetWClass"){sample.Explorer.Add(h);return true;}
    string title=GetTitle(h);
    if(title.Length==0)return true;
    if(!paths.TryGetValue(pid,out string path))paths[pid]=path=Exe(h);
    for(int id=1;id<12;id++){
     if(id==8||id==9)continue;
     if(Match(id,path,cls,title)){sample.Add(h,"std:"+id);break;}
    }
    if(targets.Count>0&&path.Length>0)
     foreach(var (exe,key) in targets)
      if(path.Equals(exe,StringComparison.OrdinalIgnoreCase)){sample.Add(h,key);break;}
   }catch{ /* A window can disappear during enumeration. */ }
   return true;
  },IntPtr.Zero);
  return sample;
 }

 // Query Explorer separately. A slow shell extension must not stall the dock.
 static readonly AutoResetEvent folderRequest=new(false);
 static Thread folderWorker;
 static WindowSample folderSample;
 static int FolderId(string[] targets,string path,string display,string title){
  if(string.IsNullOrEmpty(path)||string.IsNullOrEmpty(display)||string.IsNullOrEmpty(title))return -1;
  var cmp=StringComparison.OrdinalIgnoreCase;
  if(!title.Equals(display,cmp)&&!title.StartsWith(display+" - ",cmp)&&!title.Equals(path,cmp))return -1;
  for(int j=0;j<targets.Length;j++)if(path.Equals(targets[j],cmp))return j==0?0:j+7;
  return -1;
 }
 static WindowSample ScanFolders(){
  var found=new WindowSample();
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
  var targets=new string[3];
  string[] names={"shell:MyComputerFolder","shell:My Pictures","shell:Downloads"};
  for(int i=0;i<names.Length;i++)try{targets[i]=shell.NameSpace(names[i]).Self.Path;}catch{}
  foreach(dynamic item in shell.Windows())try{
   var h=(IntPtr)(long)item.HWND;
   if(ClassOf(h)!="CabinetWClass"||!Shape(h))continue;
   dynamic folder=item.Document.Folder;
   int id=FolderId(targets,(string)folder.Self.Path,(string)folder.Title,GetTitle(h));
   if(id>=0)found.Add(h,"std:"+id);
  }catch{ /* A tab may have closed or be navigating. */ }
  return found;
 }
 static void RequestFolders(){
  if(folderWorker==null){
   folderWorker=new Thread(()=>{
    while(folderRequest.WaitOne()){
     try{Volatile.Write(ref folderSample,ScanFolders());}
     catch{Volatile.Write(ref folderSample,null);}
    }
   }){IsBackground=true,Name="PolarSignal.Folders"};
   folderWorker.SetApartmentState(ApartmentState.STA);
   folderWorker.Start();
  }
  folderRequest.Set();
 }

 static void MergeMark(Dictionary<string,Mark> marks,string key,bool focused,bool minimized){
  if(focused&&!minimized)marks[key]=Mark.Active;
  else if(!marks.TryGetValue(key,out var state)||state==Mark.Closed)marks[key]=Mark.Open;
 }
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flags);
 static IntPtr FocusOwner(IntPtr focus){
  // Shape() skips owned modal dialogs. Attribute their focus to the main window.
  if(focus==IntPtr.Zero||GetWindow(focus,4)==IntPtr.Zero)return focus;
  var owner=GetAncestor(focus,3); // GA_ROOTOWNER
  return owner==IntPtr.Zero?focus:owner;
 }
 static void CollectMarks(WindowSample windows,WindowSample folders,IntPtr focus,long now,Dictionary<string,Mark> marks){
  marks.Clear();
  if(windows==null||now-windows.Stamp>4000)return;
  focus=FocusOwner(focus);
  void Include(IntPtr h,string key){
   if(!IsWindow(h)||!IsWindowVisible(h))return;
   MergeMark(marks,key,h==focus,IsIconic(h));
  }
  foreach(var pair in windows.Apps)foreach(var key in pair.Value)Include(pair.Key,key);
  if(folders!=null&&now-folders.Stamp<=4000)
   foreach(var pair in folders.Apps)
    if(windows.Explorer.Contains(pair.Key))foreach(var key in pair.Value)Include(pair.Key,key);
 }
 static readonly Dictionary<string,Mark> marks=new();
 static Task<WindowSample> scanning;
 static WindowSample currentSample;
 static long scanDue;
 static bool indicatorReady;
 static void IndicatorTick(){
  if(indicators.Count==0)return;
  long now=Environment.TickCount64;
  if(scanning!=null&&scanning.IsCompleted){
   if(scanning.IsCompletedSuccessfully){
    currentSample=scanning.Result;
    if(currentSample.Explorer.Count>0)RequestFolders();
    else Volatile.Write(ref folderSample,null);
   }else{_ = scanning.Exception;currentSample=null;}
   scanning=null;
  }
  if(scanning==null&&now>=scanDue){
   scanning=Task.Run(ScanWindows);scanDue=now+1000;
  }
  CollectMarks(currentSample,Volatile.Read(ref folderSample),GetForegroundWindow(),now,marks);
  foreach(var item in indicators)item.Set(marks.TryGetValue(item.Key,out var mark)?mark:Mark.Closed);
  if(!indicatorReady&&currentSample!=null){
   indicatorReady=true;
   Log("Индикаторы окон: кнопок "+indicators.Count+", с отметкой "+indicators.Count(v=>v.State!=Mark.Closed));
  }
 }
}
