using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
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
 [StructLayout(LayoutKind.Sequential)]struct LpSize{public int cx,cy;}
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellIconFactory{[PreserveSig]int GetImage(LpSize size,int flags,out IntPtr phbm);}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
 static extern void SHCreateItemFromParsingName(string path,IntPtr pbc,[MarshalAs(UnmanagedType.LPStruct)]Guid riid,[MarshalAs(UnmanagedType.Interface)]out IShellIconFactory factory);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 sealed class LpApp{public string Name="";public string Exe="";public string Path="";public int StdIndex=-1;public Entry Entry;public ImageSource Icon;}
 static Window launchpad;static Canvas lpGridLayer;static TextBox lpSearch;static TextBlock lpHint;
 static List<LpApp> lpApps;static string lpQuery="";static int lpPage;static int lpW,lpH;static ImageSource lpBg;static IntPtr lpPrev;static bool lpClosing;
 const int LpPerPage=28;
 static ImageSource LpIcon(string path){
  try{
   SHCreateItemFromParsingName(path,IntPtr.Zero,typeof(IShellIconFactory).GUID,out var factory);
   if(factory!=null)try{
    int hr=factory.GetImage(new LpSize{cx=96,cy=96},0x4|0x1,out IntPtr hbm);
    if(hr==0&&hbm!=IntPtr.Zero){try{var src=Imaging.CreateBitmapSourceFromHBitmap(hbm,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;}finally{DeleteObject(hbm);}}
   }finally{Marshal.ReleaseComObject(factory);}
  }catch{}
  return ExeIcon(path);
 }
 static string LpKey(string path){try{return "lnk:"+Path.GetFullPath(path).ToLowerInvariant();}catch{return "lnk:"+path.ToLowerInvariant();}}
 static List<LpApp> BuildLaunchpadApps(){
  var list=new List<LpApp>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  for(int i=0;i<12;i++){
   var e=defaults.items[i];string exe=ResolveExe(e.target);
   string id=exe!=""&&!Path.GetFileName(exe).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase)?"exe:"+exe:"std:"+i;
   seen.Add(id);if(e.target.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase))seen.Add(LpKey(Full(e.target)));
   names.Add(e.label);
   list.Add(new LpApp{Name=e.label,StdIndex=i,Exe=exe,Icon=Glyph(e)});
  }
  foreach(var e in layout.items){
   string k=CustomKey(e);if(k==null||!seen.Add(k))continue;
   names.Add(LabelOf(e));
   list.Add(new LpApp{Name=LabelOf(e),Entry=e,Exe=ResolveExe(e.target),Icon=Glyph(e)});
  }
  var dirs=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),"Programs"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)};
  var links=new List<(string Name,string Path,string Exe)>();
  foreach(string dir in dirs){
   try{foreach(string f in Directory.EnumerateFiles(dir,"*.lnk",SearchOption.AllDirectories)){string n=Path.GetFileNameWithoutExtension(f);if(n.Length==0||n.StartsWith("~$"))continue;links.Add((n,f,""));}}catch{}
  }
  var exeResults=new string[links.Count];
  Parallel.For(0,links.Count,i=>{exeResults[i]=ResolveExe(links[i].Path);});
  for(int i=0;i<links.Count;i++){
   string name=links[i].Name,path=links[i].Path,exe=exeResults[i];
   string id=exe!=""&&!Path.GetFileName(exe).Equals("explorer.exe",StringComparison.OrdinalIgnoreCase)?"exe:"+exe:LpKey(path);
   if(!seen.Add(id)||!names.Add(name))continue;
   list.Add(new LpApp{Name=name,Path=path,Exe=exe,Icon=LpIcon(path)});
  }
  list.Sort((a,b)=>string.Compare(a.Name,b.Name,ru,CompareOptions.IgnoreCase));
  return list;
 }
 static List<LpApp> LpFiltered(){
  var all=lpApps??new List<LpApp>();
  if(string.IsNullOrWhiteSpace(lpQuery))return all;
  string q=lpQuery.Trim();
  return all.Where(a=>a.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||(!string.IsNullOrEmpty(a.Exe)&&Path.GetFileNameWithoutExtension(a.Exe).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
 }
 static ImageSource LpCapture(int x,int y,int w,int h){
  try{
   using var full=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
   using(var g=System.Drawing.Graphics.FromImage(full))g.CopyFromScreen(x,y,0,0,new System.Drawing.Size(w,h));
   int sw=Math.Max(64,w/8),sh=Math.Max(64,h/8);
   using var small=new System.Drawing.Bitmap(sw,sh,System.Drawing.Imaging.PixelFormat.Format24bppRgb);
   using(var g=System.Drawing.Graphics.FromImage(small)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;g.DrawImage(full,0,0,sw,sh);}
   IntPtr hb=small.GetHbitmap();try{var src=Imaging.CreateBitmapSourceFromHBitmap(hb,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;}finally{DeleteObject(hb);}
  }catch{return null;}
 }
 static void FillLaunchpadGrid(){
  if(lpGridLayer==null)return;
  lpGridLayer.Children.Clear();
  var list=LpFiltered();
  int pages=Math.Max(1,(list.Count+LpPerPage-1)/LpPerPage);
  lpPage=Math.Clamp(lpPage,0,pages-1);
  double cw=Math.Min(176,(lpW-60)/7.0),ch=150;
  double x0=(lpW-7*cw)/2,y0=Math.Max(120,(lpH-4*ch)/2-28);
  if(list.Count==0){
   var none=new TextBlock{Text="Ничего не найдено",FontFamily=new FontFamily("Segoe UI"),FontSize=22,Foreground=Col("#B8DCE8"),IsHitTestVisible=false};
   none.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   Place(lpGridLayer,none,(lpW-none.DesiredSize.Width)/2,y0+ch*1.5);
  }
  for(int slot=0;slot<LpPerPage;slot++){
   int idx=lpPage*LpPerPage+slot;if(idx>=list.Count)break;
   var app=list[idx];
   var stack=new StackPanel{Width=cw-18};
   var box=new Border{Width=78,Height=78,HorizontalAlignment=HorizontalAlignment.Center};
   if(app.Icon!=null){
    var img=new Image{Source=app.Icon,Width=72,Height=72,Stretch=Stretch.Uniform,IsHitTestVisible=false};
    RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);box.Child=img;
   }else{
    box.Child=new Border{Width=70,Height=70,CornerRadius=new CornerRadius(17),Background=Col("#3890F8DC"),Child=new TextBlock{Text=app.Name.Length>0?app.Name.Substring(0,1).ToUpper(ru):"",FontFamily=new FontFamily("Segoe UI"),FontSize=34,FontWeight=FontWeights.SemiBold,Foreground=Col("#F3FAFF"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
   }
   stack.Children.Add(box);
   stack.Children.Add(new TextBlock{Text=app.Name,Margin=new Thickness(0,7,0,0),FontFamily=new FontFamily("Segoe UI"),FontSize=13.5,Foreground=Col("#F3FAFF"),TextAlignment=TextAlignment.Center,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,MaxHeight=37,IsHitTestVisible=false});
   var tile=new Border{Width=cw-10,Height=ch-12,CornerRadius=new CornerRadius(16),Background=Brushes.Transparent,Cursor=Cursors.Hand,Child=stack,Padding=new Thickness(0,10,0,0)};
   var target=app;
   tile.MouseEnter+=(s,e)=>tile.Background=Col("#26FFFFFF");
   tile.MouseLeave+=(s,e)=>tile.Background=Brushes.Transparent;
   tile.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;LaunchLpApp(target);};
   double cx=x0+(slot%7)*cw+cw/2,cy=y0+(slot/7)*ch;
   Place(lpGridLayer,tile,cx-(cw-10)/2,cy);
  }
  if(pages>1){
   double dx=(lpW-pages*16)/2,dy=lpH-56;
   for(int p=0;p<pages;p++){
    var dot=new System.Windows.Shapes.Ellipse{Width=9,Height=9,Fill=p==lpPage?Col("#90F8DC"):Col("#66FFFFFF"),Cursor=Cursors.Hand};
    int target=p;
    dot.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;lpPage=target;FillLaunchpadGrid();};
    Place(lpGridLayer,dot,dx+p*16,dy);
   }
  }
 }
 static Canvas BuildLaunchpadScene(){
  var c=new Canvas{Width=lpW,Height=lpH};
  if(lpBg!=null){
   var bg=new Image{Source=lpBg,Width=lpW,Height=lpH,Stretch=Stretch.Fill,IsHitTestVisible=false};
   RenderOptions.SetBitmapScalingMode(bg,BitmapScalingMode.Linear);
   bg.Effect=new BlurEffect{Radius=22,KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
   Place(c,bg,0,0);
  }
  var back=new Border{Width=lpW,Height=lpH,Background=new LinearGradientBrush(Color.FromArgb(0x9C,0x0E,0x22,0x35),Color.FromArgb(0xB8,0x07,0x14,0x22),90)};
  Place(c,back,0,0);
  lpGridLayer=new Canvas{Width=lpW,Height=lpH,Background=Brushes.Transparent};
  lpGridLayer.MouseLeftButtonDown+=(s,e)=>{if(ReferenceEquals(e.OriginalSource,lpGridLayer))CloseLaunchpad(true);};
  Place(c,lpGridLayer,0,0);
  FillLaunchpadGrid();
  const double pillW=380,pillH=42,pillY=34;double pillX=(lpW-pillW)/2;
  var pill=new Border{Width=pillW,Height=pillH,CornerRadius=new CornerRadius(21),Background=Col("#2EFFFFFF"),BorderBrush=Col("#5CFFFFFF"),BorderThickness=new Thickness(1),Cursor=Cursors.IBeam};
  var row=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(17,0,12,0)};
  var lens=new Canvas{Width=17,Height=17,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
  var ring=new System.Windows.Shapes.Ellipse{Width=10,Height=10,Stroke=Col("#E6FFFFFF"),StrokeThickness=1.7};
  Place(lens,ring,0,0);
  var handle=new System.Windows.Shapes.Line{X1=9.6,Y1=9.6,X2=14.5,Y2=14.5,Stroke=Col("#E6FFFFFF"),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  lens.Children.Add(handle);
  row.Children.Add(lens);
  lpSearch=new TextBox{Width=pillW-17-17-10-12,Height=40,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Col("#F6FCFF"),CaretBrush=Col("#90F8DC"),FontFamily=new FontFamily("Segoe UI"),FontSize=17,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0),SelectionBrush=Col("#6090F8DC")};
  row.Children.Add(lpSearch);
  pill.Child=row;
  pill.PreviewMouseLeftButtonDown+=(s,e)=>{if(!ReferenceEquals(e.OriginalSource,lpSearch)){e.Handled=true;lpSearch.Focus();Keyboard.Focus(lpSearch);}};
  Place(c,pill,pillX,pillY);
  lpHint=new TextBlock{Text="Поиск",FontFamily=new FontFamily("Segoe UI"),FontSize=17,Foreground=Col("#8CFFFFFF"),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
  var hintBox=new Border{Width=pillW-17-17-10-12,Height=pillH,IsHitTestVisible=false,Child=lpHint};
  Place(c,hintBox,pillX+44,pillY);
  lpSearch.TextChanged+=(s,e)=>{if(lpSearch==null||lpHint==null)return;lpHint.Visibility=lpSearch.Text.Length==0?Visibility.Visible:Visibility.Collapsed;lpQuery=lpSearch.Text;lpPage=0;FillLaunchpadGrid();};
  return c;
 }
 static void CloseLaunchpad(bool restore){
  if(lpClosing)return;lpClosing=true;
  try{
   var w=launchpad;var prev=lpPrev;launchpad=null;lpPrev=IntPtr.Zero;lpSearch=null;lpHint=null;lpGridLayer=null;lpBg=null;
   if(w!=null){try{w.Close();}catch{}}
   if(restore&&prev!=IntPtr.Zero&&IsWindow(prev))SetForegroundWindow(prev);
  }finally{lpClosing=false;}
 }
 static void OpenLaunchpad(){
  try{
   if(launchpad!=null){CloseLaunchpad(true);return;}
   CloseMenu();
   var area=Forms.Screen.PrimaryScreen.Bounds;lpW=area.Width;lpH=area.Height;
   lpPrev=GetForegroundWindow();
   if(lpApps==null)lpApps=BuildLaunchpadApps();
   lpBg=LpCapture(area.Left,area.Top,lpW,lpH);
   lpQuery="";lpPage=0;
   var w=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,Topmost=true,Title="PolarSignalLaunchpad",Left=area.Left,Top=area.Top,Width=lpW,Height=lpH};
   launchpad=w;
   w.Content=BuildLaunchpadScene();
   w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;CloseLaunchpad(true);}else if(e.Key==Key.Enter&&!string.IsNullOrWhiteSpace(lpQuery)){var l=LpFiltered();if(l.Count>0){e.Handled=true;LaunchLpApp(l[0]);}}};
   w.PreviewMouseWheel+=(s,e)=>{var l=LpFiltered();int pages=(l.Count+LpPerPage-1)/LpPerPage;if(pages>1){e.Handled=true;lpPage=(lpPage+(e.Delta<0?1:pages-1))%pages;FillLaunchpadGrid();}};
   w.Deactivated+=(s,e)=>w.Dispatcher.BeginInvoke(new Action(()=>{if(launchpad==w&&!lpClosing&&!w.IsActive)CloseLaunchpad(false);}));
   w.Show();w.Activate();
   w.Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(()=>{try{if(lpSearch!=null){lpSearch.Focus();Keyboard.Focus(lpSearch);}}catch{}}));
  }catch(Exception ex){Notify("Launchpad",ex.Message);CloseLaunchpad(false);}
 }
 static async void LaunchLpApp(LpApp app){
  CloseLaunchpad(false);
  await Task.Delay(110);
  try{
   if(app.StdIndex>=0){Launch("std:"+app.StdIndex,IntPtr.Zero,defaults.items[app.StdIndex]);return;}
   if(app.Entry!=null){InvokeEntry(app.Entry,IntPtr.Zero);return;}
   Process.Start(new ProcessStartInfo(app.Path){UseShellExecute=true});
  }catch(Exception ex){Notify("Launchpad","Не удалось открыть «"+app.Name+"»\n"+ex.Message);}
 }
 static void LaunchpadTest(){
  lpW=1280;lpH=720;lpBg=null;lpQuery="";lpPage=0;
  var sample=new List<LpApp>();
  foreach(int i in new[]{0,1,2,4,6})sample.Add(new LpApp{Name=defaults.items[i].label,StdIndex=i,Icon=Glyph(defaults.items[i])});
  sample.Add(new LpApp{Name="Без значка"});sample.Add(new LpApp{Name="Chrome Beta"});
  lpApps=sample;
  var scene=BuildLaunchpadScene();Verify(scene,"Launchpad");
  string text=VisibleText(scene);
  Assert(text.Contains("Поиск")&&text.Contains("Chrome")&&text.Contains(defaults.items[0].label)&&text.Contains("Без значка")&&text.Contains("Chrome Beta"),"launchpad text");
  lpQuery="chr";lpPage=0;FillLaunchpadGrid();
  string filtered=VisibleText(scene);
  Assert(filtered.Contains("Chrome")&&!filtered.Contains("Discord")&&!filtered.Contains("VS Code"),"launchpad filter");
  lpQuery="";lpApps=new List<LpApp>();for(int i=0;i<30;i++)lpApps.Add(new LpApp{Name="Приложение "+i});
  lpPage=0;FillLaunchpadGrid();string p0=VisibleText(scene);
  lpPage=1;FillLaunchpadGrid();string p1=VisibleText(scene);
  Assert(p0.Contains("Приложение 0")&&p0.Contains("Приложение 27")&&!p0.Contains("Приложение 28")&&p1.Contains("Приложение 28")&&p1.Contains("Приложение 29")&&!p1.Contains("Приложение 0 "),"launchpad pages");
  Verify(scene,"LaunchpadPage2");
  lpQuery="нет такого";lpPage=0;FillLaunchpadGrid();
  Assert(VisibleText(scene).Contains("Ничего не найдено"),"launchpad empty");
  var built=BuildLaunchpadApps();var dup=built.GroupBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).FirstOrDefault(g=>g.Count()>1);
  Assert(built.Count>=12&&dup==null,"launchpad dedupe");
  lpApps=null;lpQuery="";lpPage=0;lpSearch=null;lpHint=null;lpGridLayer=null;
  Log("Launchpad: сетка, поиск, страницы");
 }
}
