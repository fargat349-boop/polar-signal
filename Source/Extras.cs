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

 [DllImport("user32.dll")]static extern void keybd_event(byte k,byte scan,uint flags,UIntPtr info);
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out] ulong[] buf);
 static long idle0,k0,u0;
 static string Metrics(){
 var mem=new ulong[8];mem[0]=64;GlobalMemoryStatusEx(mem);
 GetSystemTimes(out long idle,out long kernel,out long user);
 var total=kernel-k0+user-u0;double cpu=total>0?Math.Clamp(100d*(total-idle+idle0)/total,0,100):0;
 idle0=idle;k0=kernel;u0=user;
 return "ЦП  "+cpu.ToString("0")+" %      Память  "+(mem[0]>>32)+" %";
 }
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Devices{void Enum(int a,int b,out IntPtr c);void Default(int a,int b,out AudioDev device);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface AudioDev{void Activate(ref Guid iid,int cls,IntPtr p,[MarshalAs(UnmanagedType.Interface)]out Meter api);}
 [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Meter{void GetPeakValue(out float peak);}
 static Meter meter;static double[] peaks=new double[30];static Canvas chart;static TextBlock systemText;
 static void MeterTick(){
 if(!opt.Shown[4]||chart==null)return;
 try{if(meter==null){var devices=(Devices)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));devices.Default(0,1,out var d);Guid g=typeof(Meter).GUID;d.Activate(ref g,23,IntPtr.Zero,out meter);}
 meter.GetPeakValue(out var peak);Array.Copy(peaks,1,peaks,0,29);peaks[29]=Math.Sqrt(Math.Clamp(peak,0,1));
 for(int i=0;i<30;i++){var r=(Border)chart.Children[i];r.Height=2+peaks[i]*46;Canvas.SetTop(r,50-r.Height);}
 }catch{meter=null;}
 }
 static Window[] extra=new Window[9];
 static Border ExBtn(string label,Action click,double w,double h,bool accent=false,bool left=false,double fontSize=12.5){
  var t=new TextBlock{Text=label,FontSize=fontSize,Foreground=Col(accent?"#04242D":"#E8F5FC"),FontWeight=FontWeight.FromOpenTypeWeight(accent?600:400),HorizontalAlignment=left?HorizontalAlignment.Left:HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(left?10:5,0,left?10:5,0)};
  var bg0=accent?StGrad(Color.FromRgb(0x9E,0xF5,0xE1),Color.FromRgb(0x5F,0xD4,0xC2),90):StA(0x1A,255,255,255);
  var bg1=accent?StGrad(Color.FromRgb(0xC2,0xFF,0xF2),Color.FromRgb(0x7A,0xEA,0xD8),90):StA(0x2E,255,255,255);
  var bd0=accent?StA(0x55,255,255,255):StA(0x22,255,255,255);
  var bd1=accent?StA(0x88,255,255,255):StA(0x66,0x90,0xF8,0xDC);
  var b=new Border{Child=t,CornerRadius=new CornerRadius(10),Width=w,Height=h,Background=bg0,BorderBrush=bd0,BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
  b.MouseEnter+=(s,e)=>{b.Background=bg1;b.BorderBrush=bd1;};
  b.MouseLeave+=(s,e)=>{b.Background=bg0;b.BorderBrush=bd0;};
  b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;try{click();}catch(Exception ex){Notify(label,ex.Message);}};
  return b;
 }
 static bool VisibleEntry(string p){try{var a=File.GetAttributes(p);return (a&(FileAttributes.Hidden|FileAttributes.System))==0;}catch{return false;}}
 static Canvas Small(int i){
 var c=new Canvas{Width=300,Height=i==7?214:i is 6 or 8?162:112};
 var bg=new Border{Width=c.Width,Height=c.Height,CornerRadius=new CornerRadius(19),Background=i==8?StGrad(Color.FromArgb(0xEE,0x62,0x44,0x2A),Color.FromArgb(0xE8,0x3C,0x27,0x18),125):StGrad(Color.FromArgb(0xEC,0x16,0x30,0x49),Color.FromArgb(0xE6,0x08,0x17,0x28),125),BorderBrush=Col("#91BDE7F7"),BorderThickness=new Thickness(1.3)};
 Place(c,bg,0,0);Txt(c,titlesRU[i].ToUpper(ru),18,10,260,25,12,"#90F8DC",600,true);
 if(i==3){int pos=0;foreach(var e in new[]{("Назад",177),("Пуск / пауза",179),("Далее",176)}){
 var b=ExBtn(e.Item1,()=>{keybd_event((byte)e.Item2,0,0,UIntPtr.Zero);keybd_event((byte)e.Item2,0,2,UIntPtr.Zero);},pos==1?112:74,41,false,false,13);Place(c,b,pos==0?14:pos==1?94:212,48);pos++;}}
 if(i==4){chart=new Canvas{Width=270,Height=54};for(int n=0;n<30;n++)Place(chart,new Border{Background=Col("#91F9D8"),CornerRadius=new CornerRadius(3),Width=6,Height=2},9*n,48);Place(c,chart,17,39);}
 if(i==5){systemText=new TextBlock{Foreground=Col("#E8F5FC"),FontSize=17,Text=Metrics()};Place(c,systemText,18,53);}
 if(i==6||i==8){
  string text=i==6?opt.Note:opt.Sticker;bool empty=string.IsNullOrWhiteSpace(text);
  var s=new TextBlock{Text=empty?"Правый клик по виджету → Настройки, чтобы добавить текст":text,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.CharacterEllipsis,Width=268,Height=102,Foreground=empty?StA(0x99,0xCF,0xE3,0xEE):Brushes.White,FontSize=empty?14:i==6?15:19};Place(c,s,17,41);}
 if(i==7){
 var header=ExBtn("Открыть папку",()=>OpenItem(opt.Folder),126,27,true,false,12);Place(c,header,157,7);
 try{int n=0;foreach(string p in Directory.EnumerateFileSystemEntries(opt.Folder).Where(VisibleEntry).Take(5)){
 var b=ExBtn(Path.GetFileName(p),()=>OpenItem(p),266,27,false,true,12.5);Place(c,b,17,48+31*n++);}
 if(n==0)Txt(c,"Папка пуста",18,64,252,31,16);
 }catch{Txt(c,"Нет доступа к папке",18,64,252,31,16);}}
 var o=Shrink(c,opt.Scale[i]);AttachDrag(o,i);return o;
 }
 static void OpenItem(string path){try{Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}catch(Exception e){Notify("Не удалось открыть",e.Message);}}
 static void UpdateExtras(bool change){
 for(int i=3;i<9;i++){
 if(!opt.Shown[i]){extra[i]?.Hide();continue;}
 if(!change&&extra[i]!=null)continue;
 var c=Small(i);var w=extra[i];
 if(w==null){w=extra[i]=Screen(c,opt.X[i],opt.Y[i],true);w.Title="PolarExtra"+i;}
 else{w.Width=c.Width;w.Height=c.Height;w.Left=opt.X[i];w.Top=opt.Y[i];w.Content=c;if(!w.IsVisible){w.Show();Lower(new WindowInteropHelper(w).Handle);}}
 w.Opacity=opt.Opacity[i];}
 }
}