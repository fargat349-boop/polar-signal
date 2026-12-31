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

 static JsonSerializerOptions json=new(){PropertyNameCaseInsensitive=true,WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
 static bool testing,ready;
 static string[] titlesRU={"Часы","Календарь","Погода","Плеер","Визуализатор","Система","Заметки","Папка","Стикер"};
 sealed class Options {
 public bool[] Shown{get;set;}=new[]{true,true,true,false,false,false,false,false,false};
 public double[] Scale{get;set;}=new[]{.67,.67,.67,1,1,1,1,1,1};
 public double[] Opacity{get;set;}=new double[]{.97,1,1,1,1,1,1,1,1};
 public int[] X{get;set;}=new[]{2059,2264,2057,2100,2100,2100,1800,300,800};
 public int[] Y{get;set;}=new[]{104,116,289,420,550,680,850,450,500};
 public bool Seconds{get;set;}=true;public bool AmPm{get;set;} public bool Date{get;set;}=true;public bool Fahrenheit{get;set;} public bool ShowBar{get;set;}=true;
 public string Font{get;set;}="Segoe UI";public string Folder{get;set;}=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
 public string Note{get;set;}="";public string Sticker{get;set;}="";public bool Pause{get;set;}
 }
 static Options opt=new();
 static void Atomic(string dest,string content){
 string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
 File.WriteAllText(tmp,content,new UTF8Encoding(false));
 if(File.Exists(dest)){
 var history=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PolarSignal-Backups");if(testing)history=Path.Combine(app,"TestHistory");Directory.CreateDirectory(history);
 string copy=Path.Combine(history,Path.GetFileName(dest)+"."+DateTime.Now.ToString("yyyyMMdd-HHmmssfffffff"));
 File.Copy(dest,copy,false);
 if(!File.ReadAllBytes(dest).SequenceEqual(File.ReadAllBytes(copy)))throw new IOException("Копия не совпадает");
 File.Replace(tmp,dest,null);
 }else File.Move(tmp,dest);
 }
 static void ApplyValues(){
 seconds=opt.Seconds;twelve=opt.AmPm;showDate=opt.Date;fahrenheit=opt.Fahrenheit;font=opt.Font;
 for(int i=0;i<3;i++){zoom[i]=opt.Scale[i];xx[i]=opt.X[i];yy[i]=opt.Y[i];}
 if(lastC.HasValue)temperature=Degrees(lastC.Value);
 }
 static void Commit(){
 ApplyValues();Atomic(cfg,JsonSerializer.Serialize(opt,json));
 if(ready){Present(DateTime.Now,true);UpdateExtras(true);MiniTick(DateTime.Now);PauseFlag();
  if(opt.ShowBar){if(bar==null)StartBar();else if(!bar.IsVisible){bar.Show();RegisterBar();barFg=GetForegroundWindow();MenuTick(DateTime.Now);}}
  else if(bar!=null){CloseMenu();UnregisterBar();bar.Hide();}}
 }
 static void PauseFlag(){var f=Path.Combine(app,"paused.flag");if(opt.Pause&&!File.Exists(f))File.WriteAllText(f,"pause");if(!opt.Pause&&File.Exists(f))File.Move(f,Path.Combine(app,"resumed-"+DateTime.Now.ToString("yyyyMMddHHmmssfff")+".log"));}
 static void Load(){
 Directory.CreateDirectory(app);Directory.CreateDirectory(Path.Combine(app,"Icons"));
 defaults=ParsePanel(File.ReadAllText(Path.Combine(root,"panel.defaults.json")));
 if(!File.Exists(PanelFile))File.Copy(Path.Combine(root,"panel.defaults.json"),PanelFile);
 layout=defaults;try{UpdatePanel(true);}catch{Log("Ошибка чтения панели");}
 if(!File.Exists(feed))File.Copy(Path.Combine(root,"Defaults","weather.json"),feed);
 using var city=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Defaults","city.json")));cityName=city.RootElement.GetProperty("City").GetString();
 if(File.Exists(cfg)){var o=JsonSerializer.Deserialize<Options>(File.ReadAllText(cfg),json);
 if(o==null||o.Scale.Length!=9||o.X.Length!=9||o.Y.Length!=9||o.Shown.Length!=9||o.Opacity.Length!=9)throw new InvalidDataException("Настройки повреждены");opt=o;
 }else Atomic(cfg,JsonSerializer.Serialize(opt,json));
 ApplyValues();try{ReadWeather();}catch{condition="Нет данных";}
 }
 static string Launcher=>Path.Combine(root,"PolarSignal.exe");
 static string StartupPath=>Path.Combine(testing?app:Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Полярный сигнал.lnk");
 static bool Startup(){
 if(!File.Exists(StartupPath))return false;
 dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic s=w.CreateShortcut(StartupPath);
 return string.Equals(s.TargetPath,Launcher,StringComparison.OrdinalIgnoreCase)&&s.Arguments=="--login";
 }
 static void SetStartup(bool enable){
 if(enable==Startup())return;
 if(enable){
 if(File.Exists(StartupPath))throw new IOException("Имя ярлыка уже занято");
 if(!testing&&!File.Exists(Path.Combine(app,"active.flag")))throw new InvalidOperationException("Сначала завершите переход на новый рабочий стол.");
 dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));dynamic s=w.CreateShortcut(StartupPath);
 s.TargetPath=Launcher;s.Arguments="--login";s.WorkingDirectory=root;s.Description="Полярный сигнал";s.Save();
 if(!Startup())throw new IOException("Автозапуск не записан");
 }else if(Startup()){
 var saved=Path.Combine(app,"startup-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".lnk");
 File.Copy(StartupPath,saved);if(!File.ReadAllBytes(saved).SequenceEqual(File.ReadAllBytes(StartupPath)))throw new IOException();
 File.Move(StartupPath,saved+".disabled");
 }
 }
}