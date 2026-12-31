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

 sealed class Entry {
 public string id{get;set;}="";public string label{get;set;}="";public string target{get;set;}="";public string args{get;set;}="";public string workingDirectory{get;set;}="";public string icon{get;set;}="";
 }
 sealed class Layout {public int version{get;set;}=1;public List<Entry> items{get;set;}=new();}
 static string PanelFile=>Path.Combine(app,"panel.json");
 static Layout layout,defaults;
 static long panelTime;static int page;static Window shelf;
 static string Full(string path){path=Environment.ExpandEnvironmentVariables(path??"");return Path.IsPathRooted(path)?path:Path.Combine(root,path);}
 static ProcessStartInfo StartInfo(Entry e){
 var target=Environment.ExpandEnvironmentVariables(e.target);
 if(!target.Contains(':')&&!Path.IsPathRooted(target)&&File.Exists(Full(target)))target=Full(target);
 return new ProcessStartInfo(target,Environment.ExpandEnvironmentVariables(e.args??"")){UseShellExecute=true,WorkingDirectory=string.IsNullOrWhiteSpace(e.workingDirectory)?Environment.GetFolderPath(Environment.SpecialFolder.UserProfile):Full(e.workingDirectory)};
 }
 static Layout ParsePanel(string raw){
 var l=JsonSerializer.Deserialize<Layout>(raw,json);
 if(l==null||l.version!=1||l.items==null||l.items.Any(x=>x==null||string.IsNullOrWhiteSpace(x.target)))throw new InvalidDataException("Проверьте список кнопок");
 return l;
 }
 static void UpdatePanel(bool force=false){
  if(!File.Exists(PanelFile))return;
  var stamp=File.GetLastWriteTimeUtc(PanelFile).Ticks;
  if(!force&&stamp==panelTime)return;
  var l=ParsePanel(File.ReadAllText(PanelFile));
  layout=l;page=Math.Clamp(page,0,Math.Max(0,(l.items.Count-1)/12));panelTime=stamp;
  if(shelf!=null)RefreshShelf();
 }
 static int Identify(Entry e)=>defaults.items.FindIndex(x=>string.Equals(x.target,e.target,StringComparison.OrdinalIgnoreCase)&&string.Equals(x.args??"",e.args??"",StringComparison.Ordinal));
 static string ResolveExe(string target){
  try{
   target=Environment.ExpandEnvironmentVariables(target??"").Trim();if(target.Length==0)return "";
   string p=Full(target);if(Directory.Exists(p)||!File.Exists(p))return "";
   if(p.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)){
    dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic s=w.CreateShortcut(p);
    string t=(string)s.TargetPath;if(string.IsNullOrWhiteSpace(t))return "";
    t=Environment.ExpandEnvironmentVariables(t).Trim();if(t.Length==0||!File.Exists(t))return "";return Path.GetFullPath(t);
   }
   return Path.GetFullPath(p);
  }catch{return "";}
 }
 // A custom entry is tracked when it points to a real program. Explorer folders use shell arguments and are matched only as defaults.
 static string CustomKey(Entry e){
  if(e==null||string.IsNullOrWhiteSpace(e.target))return null;
  if(e.target.StartsWith("widget:",StringComparison.OrdinalIgnoreCase))return null;
  if(Identify(e)>=0)return null;
  string exe=ResolveExe(e.target);if(exe==""||Path.GetFileName(exe).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))return null;
  return "exe:"+exe.ToLowerInvariant();
 }
 static string KeyFor(Entry e){int id=Identify(e);return id>=0&&id<12?"std:"+id:CustomKey(e);}
 static List<(string,string)> CustomExes(){
  var list=new List<(string,string)>();
  foreach(var e in layout.items){string k=CustomKey(e);if(k!=null)list.Add((k.Substring(4),k));}
  return list;
 }
 static void InvokeEntry(Entry item,IntPtr current){
  if(item.target.StartsWith("widget:",StringComparison.OrdinalIgnoreCase)){
   int j=Array.IndexOf(new[]{"widget:clock","widget:calendar","widget:weather"},item.target.ToLowerInvariant());
   if(j>=0){opt.Shown[j]=!opt.Shown[j];Commit();}return;
  }
  string key=KeyFor(item);if(key!=null){Launch(key,current,item);return;}
  if(lastCustom.TryGetValue(item.target,out var untilTime)&&Environment.TickCount64<untilTime)return;
  lastCustom[item.target]=Environment.TickCount64+1000;
  try{Process.Start(StartInfo(item));}catch(Exception ex){Notify("Не удалось открыть «"+item.label+"»",ex.Message);}
 }
 static Dictionary<string,long> lastCustom=new();
 static ImageSource Glyph(Entry item){
 try{
 string icon=Full(item.icon);if(!File.Exists(icon))icon=Full(item.target);
 if(Directory.Exists(Full(item.target)))icon=Full(@"Profile\App9.png");if(!File.Exists(icon))return null;
 var ext=Path.GetExtension(icon).ToLowerInvariant();
 if(ext==".ico"||ext==".png"||ext==".jpg"||ext==".jpeg"||ext==".bmp"){
 var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=72;using var stream=File.OpenRead(icon);b.StreamSource=stream;b.EndInit();b.Freeze();return b;}
 using var ico=System.Drawing.Icon.ExtractAssociatedIcon(icon);if(ico==null)return null;
 var source=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());source.Freeze();return source;
 }catch{return null;}
 }
 static List<(TextBlock,string)> minis=new();
 static void MiniTick(DateTime t){
 foreach(var (v,k) in minis){string next=k switch{"widget:clock"=>TimeText(t)+(twelve?"\n"+Meridiem(t):""),"widget:calendar"=>t.ToString("dd MMM",ru),_=>temperature};if(v.Text!=next)v.Text=next;}
 }
 static List<(double X,ScaleTransform Scale)> art=new();
 static void Magnify(List<(double X,ScaleTransform Scale)> art,double hover,bool animate=true){
  foreach(var (x,scale) in art){
   double f=double.IsNaN(hover)?1:Math.Abs(x-hover) switch{<1=>1.5,<=118=>1.2,<=236=>1.08,_=>1};
   if(!animate){scale.ScaleX=scale.ScaleY=f;continue;}
   var d=new System.Windows.Media.Animation.DoubleAnimation(f,TimeSpan.FromMilliseconds(130)){FillBehavior=System.Windows.Media.Animation.FillBehavior.HoldEnd};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,d);
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,d);
  }
 }
 static Canvas Dock(){
 var c=Panel(1664,282,"ClearDock");minis.Clear();indicators.Clear();
 Place(c,new Border{Background=Brushes.Transparent,Width=1448,Height=148,CornerRadius=new CornerRadius(37)},108,86);var entries=layout.items.Skip(12*page).Take(12).ToArray();
 if(entries.Length==0)Txt(c,"Правая кнопка мыши — настроить панель",120,114,1424,90,25);
 art=new List<(double,ScaleTransform)>();
 for(int j=0;j<entries.Length;j++){
 var e=entries[j];int slot=j+(12-entries.Length)/2;double mx=194+112*slot+22*(slot/4);
 var tag=e.target.ToLowerInvariant();
 if(tag.StartsWith("widget:")){
  var mini=new TextBlock{Foreground=Col("#9AFAE3"),TextAlignment=TextAlignment.Center,FontSize=22,FontWeight=FontWeights.SemiBold};minis.Add((mini,tag));
  Place(c,new Viewbox{Child=mini,Width=96,Height=46,IsHitTestVisible=false},mx-48,117);
 }else{
 AddIndicator(c,mx,e);
 var icon=Glyph(e);
 if(icon!=null){
  var scale=new ScaleTransform(1,1);var holder=new Canvas{Width=50,Height=50,RenderTransformOrigin=new Point(0.5,1),RenderTransform=scale};
  if(Identify(e)==5)Place(holder,new System.Windows.Shapes.Ellipse{Width=48,Height=48,Fill=Col("#FCFAF9")},1,1);
  var view=new Image{Source=icon,Width=50,Height=50,IsHitTestVisible=false};RenderOptions.SetBitmapScalingMode(view,BitmapScalingMode.HighQuality);
  Place(holder,view,0,0);Place(c,holder,mx-25,115);art.Add((mx,scale));
 }
 else {if(Identify(e)==5)Disk(c,mx,140,24,"#FCFAF9");Txt(c,"◆",mx-32,116,64,48,38,"#90F8DC");}
 }
 var label=string.IsNullOrWhiteSpace(e.label)?Path.GetFileNameWithoutExtension(e.target):e.label;
 if(label.Length>12&&label.Contains(' ')){var ix=label.IndexOf(' ');Txt(c,label[..ix],mx-53,167,106,23,17.5,"#F3FAFF",500);Txt(c,label[(ix+1)..],mx-53,188,106,23,17.5,"#F3FAFF",500);}
 else Txt(c,label,mx-53,168,106,42,18,"#F3FAFF",500);
 var box=new Border{Width=106,Height=124,CornerRadius=new CornerRadius(24),BorderThickness=new Thickness(0),Background=Brushes.Transparent,Cursor=Cursors.Hand,Tag=j};
 box.MouseEnter+=(s,a)=>Magnify(art,mx);
 box.MouseLeave+=(s,a)=>Magnify(art,double.NaN);
 IntPtr initial=IntPtr.Zero;
 box.MouseLeftButtonDown+=(s,a)=>{initial=Environment.TickCount64-beforeTime<200?beforeMouse:GetForegroundWindow();box.CaptureMouse();a.Handled=true;};
 box.MouseLeftButtonUp+=(s,a)=>{if(!box.IsMouseCaptured)return;var pos=a.GetPosition(box);bool inside=pos.X>=0&&pos.X<box.ActualWidth&&pos.Y>=0&&pos.Y<box.ActualHeight;box.ReleaseMouseCapture();if(inside)InvokeEntry(e,initial);a.Handled=true;};
 Place(c,box,mx-53,98);}
 if(layout.items.Count>12){
 foreach(int step in new[]{-1,1}){var arrow=new TextBlock{Text=step<0?"‹":"›",FontSize=38,Foreground=Brushes.White,Cursor=Cursors.Hand};arrow.MouseLeftButtonUp+=(s,a)=>ChangePage(step);Place(c,arrow,step<0?115:1528,134);}
 c.MouseWheel+=(s,a)=>ChangePage(a.Delta<0?1:-1);
 }
 c.MouseRightButtonUp+=(s,a)=>EditPanel();MiniTick(DateTime.Now);return c;
 }
 static void RefreshShelf(){shelf.Content=Shrink(Dock(),.75);}
 static void ChangePage(int k){int pages=(layout.items.Count+11)/12;if(pages==0)return;page=(page+k+pages)%pages;RefreshShelf();}
 static void EditPanel(){
 try{var exe=Path.Combine(root,"PolarPanelEditor.exe");if(!File.Exists(exe)){Notify("Редактор панели","Компонент пока не установлен.");return;}
 Process.Start(new ProcessStartInfo(exe,"--config \""+PanelFile+"\""){UseShellExecute=true,WorkingDirectory=root});}catch(Exception e){Notify("Редактор",e.Message);}
 }
}