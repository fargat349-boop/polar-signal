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
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool FlashWindow(IntPtr w,bool invert);

 delegate bool Visit(IntPtr h,IntPtr data);
 [DllImport("user32.dll")]static extern bool EnumWindows(Visit cb,IntPtr a);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,[Out]int[] r);
 [DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr h,int flags);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 const string termName="PowerShell · PolarSignal";
 static IntPtr beforeMouse;
 static long beforeTime;
 static readonly Dictionary<string,bool> busy=new();static readonly Dictionary<string,long> until=new();
 static readonly Dictionary<string,IntPtr> last=new();
 static string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string GetTitle(IntPtr h){var b=new StringBuilder(500);GetWindowText(h,b,b.Capacity);return b.ToString();}
 static string ClassOf(IntPtr h){var b=new StringBuilder(256);GetClassName(h,b,b.Capacity);return b.ToString();}
 static string Exe(IntPtr h){GetWindowThreadProcessId(h,out uint pid);try{using var p=Process.GetProcessById((int)pid);return p.MainModule.FileName;}catch{return "";}}
 static bool Match(int i,string file,string cl,string title){
  string path=file.ToLowerInvariant();
  return i switch{
   1=>path==@"c:\program files\google\chrome\application\chrome.exe"&&cl=="Chrome_WidgetWin_1",
   2=>path==Path.Combine(local,@"Programs\Microsoft VS Code\Code.exe").ToLowerInvariant()&&cl=="Chrome_WidgetWin_1",
   3=>path.Contains(@"\windowsapps\microsoft.windowsterminal_")&&path.EndsWith(@"\windowsterminal.exe")&&cl=="CASCADIA_HOSTING_WINDOW_CLASS"&&title.Contains(termName,StringComparison.Ordinal),
   4=>path.StartsWith(Path.Combine(local,@"Discord\app-").ToLowerInvariant())&&path.EndsWith(@"\discord.exe")&&cl=="Chrome_WidgetWin_1",
   5=>path.StartsWith(@"c:\program files\windowsapps\openai.codex_")&&path.EndsWith(@"_2p2nqsd0c76g0\app\chatgpt.exe")&&cl=="Chrome_WidgetWin_1",
   6=>(Path.GetFileName(path)=="steam.exe"||path.Contains(@"\steam\bin\cef\")&&path.EndsWith(@"\steamwebhelper.exe"))&&title.Equals("Steam",StringComparison.OrdinalIgnoreCase),
   7=>path.Contains(@"\windowsapps\microsoft.zunemusic_")&&path.EndsWith(@"\microsoft.media.player.exe"),
   10=>cl=="TaskManagerWindow"||path==@"c:\windows\system32\taskmgr.exe",
   11=>path==@"c:\windows\immersivecontrolpanel\systemsettings.exe"||path==@"c:\windows\system32\applicationframehost.exe"&&(title=="Параметры"||title=="Настройки"||title=="Settings"),
   _=>false};
 }
 static bool Shape(IntPtr h,bool checkVisible=true){
  if(checkVisible&&!IsWindowVisible(h))return false;
  if((GetWindowLongW(h,-20)&0x08000080)!=0||GetWindow(h,4)!=IntPtr.Zero)return false;
  if(DwmGetWindowAttribute(h,14,out var cl,4)==0&&cl!=0)return false;
  if(IsIconic(h))return true;
  int[] r=new int[4];return GetWindowRect(h,r)&&r[2]-r[0]>=160&&r[3]-r[1]>=95&&MonitorFromWindow(h,0)!=IntPtr.Zero;
 }
 static HashSet<IntPtr> FolderWindows(int i){
  var hits=new HashSet<IntPtr>();
  try{
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   string path=shell.NameSpace(i==0?"shell:MyComputerFolder":i==8?"shell:My Pictures":"shell:Downloads").Self.Path;
   foreach(dynamic item in shell.Windows())try{
    var h=(IntPtr)(long)item.HWND;
    if(ClassOf(h)!="CabinetWClass"||!Shape(h))continue;
    string curr=item.Document.Folder.Self.Path;
    if(string.Equals(path,curr,StringComparison.OrdinalIgnoreCase)&&GetTitle(h).Contains((string)item.Document.Folder.Title,StringComparison.OrdinalIgnoreCase))hits.Add(h);
   }catch{}
  }catch{}
  return hits;
 }
 static IntPtr Choose(List<IntPtr> wins,IntPtr active,IntPtr prev){
  if(wins.Contains(active))return active;
  if(wins.Contains(prev)&&!IsIconic(prev))return prev;
  var visible=wins.FirstOrDefault(h=>!IsIconic(h));
  return visible!=IntPtr.Zero?visible:wins.Contains(prev)?prev:wins.FirstOrDefault();
 }
 static int KeyId(string key)=>key.StartsWith("std:",StringComparison.Ordinal)?int.Parse(key.Substring(4)):-1;
 static IntPtr Existing(string key,IntPtr active=default){
  int i=KeyId(key);
  bool folder=i==0||i==8||i==9;var folders=folder?FolderWindows(i):null;
  var list=new List<IntPtr>();
  EnumWindows((h,l)=>{try{
   if(folder){if(folders.Contains(h))list.Add(h);return true;}
   if(!Shape(h))return true;
   string cl=ClassOf(h);string title=GetTitle(h);if(title.Length==0)return true;
   string file=Exe(h);
   if(i>=0){if(Match(i,file,cl,title))list.Add(h);}
   else if(file.Equals(key.Substring(4),StringComparison.OrdinalIgnoreCase))list.Add(h);
  }catch{}return true;},IntPtr.Zero);
  return Choose(list,active,last.TryGetValue(key,out var prev)?prev:IntPtr.Zero);
 }
 static string Plan(bool found,bool current,bool iconic,bool wait)=>found?(current&&!iconic?"minimize":iconic?"restore":"show"):wait?"wait":"launch";
 static async void Launch(string key,IntPtr active,Entry item){
  if(busy.TryGetValue(key,out bool running)&&running)return;busy[key]=true;
  try{
   int i=KeyId(key);string name=i>=0?"Button "+i:key;
   var h=Existing(key,active);string action=Plan(h!=IntPtr.Zero,h==active,IsIconic(h),Environment.TickCount64<(until.TryGetValue(key,out var untilAt)?untilAt:0));
   if(action=="wait")return;
   if(h!=IntPtr.Zero){
    last[key]=h;until[key]=0;
    if(action=="minimize"){ShowWindowAsync(h,6);await System.Threading.Tasks.Task.Delay(160);Log(name+" minimized="+IsIconic(h));return;}
    if(IsIconic(h)){ShowWindowAsync(h,9);await System.Threading.Tasks.Task.Delay(100);}
    if(!IsWindow(h))return;
    if(GetForegroundWindow()!=h)SetForegroundWindow(h);
    await System.Threading.Tasks.Task.Delay(200);
    bool ok=GetForegroundWindow()==h;
    if(!ok&&IsWindow(h))FlashWindow(h,true);Log(name+" "+action+" foreground="+ok);return;
   }
   if(i==3&&last.TryGetValue(key,out var terminal)&&terminal!=IntPtr.Zero&&IsWindow(terminal)&&ClassOf(terminal)=="CASCADIA_HOSTING_WINDOW_CLASS"){Log("Terminal has another active tab; skipped");return;}
   var start=StartInfo(item);
   if(i==6)foreach(var p in Process.GetProcessesByName("steam")){try{start=new ProcessStartInfo(p.MainModule.FileName,"steam://open/main"){UseShellExecute=true};break;}catch{}}
   if(i==4&&Process.GetProcessesByName("Discord").Length>0)start=new ProcessStartInfo(Path.Combine(local,@"Discord\Discord.exe")){UseShellExecute=true};
   if(i==5&&Process.GetProcessesByName("ChatGPT").Any(p=>{try{return p.MainModule.FileName.Contains(@"\OpenAI.Codex_",StringComparison.OrdinalIgnoreCase);}catch{return false;}})){
    Log("ChatGPT running without eligible main window; no duplicate launch");return;
   }
   until[key]=Environment.TickCount64+(i==3||i==5||i==6||i==4?12000:5000);
   Process.Start(start);Log(name+" shell accepted");
   for(int k=0;k<16;k++){await System.Threading.Tasks.Task.Delay(300);if(until[key]==0)break;var opened=Existing(key);if(opened!=IntPtr.Zero){last[key]=opened;until[key]=0;break;}}
  }catch(Exception e){Log(key+" "+e.GetType().Name);}
  finally{busy[key]=false;}
 }
 static void TaskTest(){
  Assert(Plan(false,false,false,false)=="launch"&&Plan(false,false,false,true)=="wait"&&Plan(true,true,false,false)=="minimize"&&Plan(true,false,true,false)=="restore"&&Plan(true,false,false,false)=="show","states");
  var pa=new HwndSourceParameters("PolarTestA"){Width=500,Height=300,WindowStyle=0,ExtendedWindowStyle=0};
  var pb=new HwndSourceParameters("PolarTestB"){Width=1,Height=1,WindowStyle=0,ExtendedWindowStyle=0};
  using var a=new HwndSource(pa);using var b=new HwndSource(pb);
  Assert(!IsWindowVisible(a.Handle)&&!IsWindowVisible(b.Handle)&&!Shape(b.Handle,false),"isolated");
  var wins=new List<IntPtr>{a.Handle,b.Handle};
  Assert(Choose(wins,b.Handle,a.Handle)==b.Handle&&Choose(wins,IntPtr.Zero,a.Handle)==a.Handle,"selection");
  const string wt=@"C:\Program Files\WindowsApps\Microsoft.WindowsTerminal_123\WindowsTerminal.exe";
  Assert(!Match(3,wt,"CASCADIA_HOSTING_WINDOW_CLASS","Windows PowerShell")&&Match(3,wt,"CASCADIA_HOSTING_WINDOW_CLASS",termName),"terminal isolation");
  for(int j=0;j<12;j++){var h=Existing("std:"+j);if(h!=IntPtr.Zero)Log("Eligible "+j+" hwnd="+h+" minimized="+IsIconic(h));}
  Assert(Match(6,@"C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe","SDL_app","Steam")&&!Match(6,@"C:\Program Files (x86)\Steam\bin\cef\cef.win64\steamwebhelper.exe","SDL_app","Friends"),"steam");
  int launches=0;long guard=0;foreach(int ms in new[]{0,400,1200,2000}){if(Plan(false,false,false,ms<guard)=="launch"){launches++;guard=ms+12000;}}Assert(launches==1,"repeat guard");
  Log("Task test passed; hidden windows, selection, states, terminal isolation");
 }
}
