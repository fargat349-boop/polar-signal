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

 static Forms.NotifyIcon tray;static Window prefs;
 static Button Button(string name,Action fn){
 var b=new Button{Content=name,FontSize=14,Padding=new Thickness(9,5,9,5),Margin=new Thickness(3),Foreground=Col("#ECF6FC"),Background=Col("#23475A"),BorderBrush=Col("#48748A"),Cursor=Cursors.Hand};
 b.Click+=(s,e)=>{try{fn();}catch(Exception ex){Notify(name,ex.Message);}};return b;}
 static void Notify(string name,string msg){
 if(tray!=null&&!testing){tray.ShowBalloonTip(4500,name,msg,Forms.ToolTipIcon.Info);}else Log(name+" "+msg);}
 static TextBlock Caption(string s,int size=14,string color="#DFEBF4")=>new TextBlock{Text=s,FontSize=size,Foreground=Col(color),Margin=new Thickness(5,6,5,6),TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
 static CheckBox Check(string label,bool value,Action<bool> apply){
 var v=new CheckBox{Content=label,IsChecked=value,Foreground=Brushes.White,FontSize=15,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(6,8,12,8),Cursor=Cursors.Hand};
 v.Click+=(s,e)=>{try{apply(v.IsChecked==true);}catch(Exception ex){v.IsChecked=!v.IsChecked;Notify("Настройки",ex.Message);}};return v;}
 static Window Settings(int index=0,bool hidden=false){
 if(!hidden&&prefs!=null){prefs.Activate();return prefs;}
 var w=new Window{Title="Полярный сигнал  •  Настройки",Width=735,Height=636,MinWidth=650,MinHeight=570,Background=Col("#0B1C2A"),WindowStartupLocation=WindowStartupLocation.CenterScreen,FontFamily=new FontFamily("Segoe UI")};
 var box=new DockPanel{Margin=new Thickness(23)};
 w.Content=box;
 var top=new StackPanel();DockPanel.SetDock(top,System.Windows.Controls.Dock.Top);box.Children.Add(top);
 top.Children.Add(Caption("Полярный сигнал",27,"#9CF4DF"));
 var actions=new WrapPanel();top.Children.Add(actions);
 actions.Children.Add(Button("Редактор панели",EditPanel));
 actions.Children.Add(Check("При входе в Windows",Startup(),SetStartup));
 actions.Children.Add(Check("Пауза обоев",opt.Pause,v=>{opt.Pause=v;Commit();}));
 actions.Children.Add(Check("Строка меню",opt.ShowBar,v=>{opt.ShowBar=v;Commit();}));
 top.Children.Add(Caption("Три экрана   /   Пауза в игре автоматически   /   Правый клик на панели открывает редактор",13,"#ADC6DB"));
 var bottom=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(bottom,System.Windows.Controls.Dock.Bottom);box.Children.Add(bottom);
 bottom.Children.Add(Button("Закрыть",w.Close));
 var list=new ListBox{Width=175,Margin=new Thickness(0,15,12,12),FontSize=16,Background=Col("#163145"),Foreground=Brushes.White,BorderThickness=new Thickness(0)};
 foreach(var n in titlesRU)list.Items.Add(new ListBoxItem{Content=n,Padding=new Thickness(11,10,5,10)});
 DockPanel.SetDock(list,System.Windows.Controls.Dock.Left);box.Children.Add(list);
 var pane=new StackPanel{Margin=new Thickness(8,9,4,0)};box.Children.Add(new ScrollViewer{Content=pane,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
 void Fill(int i){
 pane.Children.Clear();pane.Children.Add(Caption(titlesRU[i],22,"#9CF4DF"));
 pane.Children.Add(Check("Показывать на рабочем столе",opt.Shown[i],v=>{opt.Shown[i]=v;Commit();}));
 var offsets=new WrapPanel();pane.Children.Add(offsets);
 TextBox Input(string name,int current){offsets.Children.Add(Caption(name));var tb=new TextBox{Text=current.ToString(),Width=75,Padding=new Thickness(6),VerticalAlignment=VerticalAlignment.Center};offsets.Children.Add(tb);return tb;}
 var x=Input("X",opt.X[i]);var y=Input("Y",opt.Y[i]);
 offsets.Children.Add(Button("Переместить",()=>{
 if(!int.TryParse(x.Text,out var nx)||!int.TryParse(y.Text,out var ny)||!Forms.Screen.AllScreens.Any(d=>d.WorkingArea.Contains(nx+30,ny+30)))throw new Exception("Укажите координаты на одном из трёх экранов.");
 opt.X[i]=nx;opt.Y[i]=ny;Commit();}));
 offsets.Children.Add(Button("Исходное",()=>{var baseline=new Options();opt.X[i]=baseline.X[i];opt.Y[i]=baseline.Y[i];opt.Scale[i]=baseline.Scale[i];opt.Opacity[i]=baseline.Opacity[i];Commit();Fill(i);}));
 void Bar(string name,double current,double min,double max,Action<double> fn){
 var row=new DockPanel();pane.Children.Add(row);var t=Caption(name+"   "+Math.Round(current*100)+" %");t.Width=181;row.Children.Add(t);
 var slide=new Slider{Minimum=min,Maximum=max,TickFrequency=.01,IsSnapToTickEnabled=true,Value=current,Margin=new Thickness(7,7,5,3)};
 var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};delay.Tick+=(o,e)=>{delay.Stop();fn(slide.Value);Commit();};
 slide.ValueChanged+=(z,e)=>{t.Text=name+"   "+Math.Round(slide.Value*100)+" %";delay.Stop();delay.Start();};row.Children.Add(slide);}
 Bar("Размер",opt.Scale[i],.35,1.8,v=>opt.Scale[i]=v);Bar("Непрозрачность",opt.Opacity[i],.18,1,v=>opt.Opacity[i]=v);
 if(i==0){var flags=new WrapPanel();pane.Children.Add(flags);
 flags.Children.Add(Check("Секунды",opt.Seconds,v=>{opt.Seconds=v;Commit();}));
 flags.Children.Add(Check("12 ч · AM/PM",opt.AmPm,v=>{opt.AmPm=v;Commit();}));flags.Children.Add(Check("Дата",opt.Date,v=>{opt.Date=v;Commit();}));
 pane.Children.Add(Caption("Шрифт цифр"));
 var fonts=new ComboBox{ItemsSource=Fonts.SystemFontFamilies.Select(z=>z.Source).OrderBy(z=>z).ToArray(),SelectedItem=opt.Font,Margin=new Thickness(5),FontSize=15,Padding=new Thickness(7)};
 fonts.SelectionChanged+=(o,e)=>{if(fonts.SelectedItem is string s){opt.Font=s;Commit();}};pane.Children.Add(fonts);}
 if(i==1)pane.Children.Add(Caption("Первый день недели — понедельник. Текущий день подсвечивается автоматически."));
 if(i==2){pane.Children.Add(Caption(cityName+"    ·    "+temperature+"    ·    "+condition,17));
 pane.Children.Add(Check("Показывать °F вместо °C",opt.Fahrenheit,v=>{opt.Fahrenheit=v;Commit();Fill(i);}));
 pane.Children.Add(Button("Обновить погоду",async()=>{await Fetch(true);Fill(2);}));
 pane.Children.Add(Caption("Данные Open-Meteo. Для прогноза используется округлённый район города. Без сети виден последний прогноз.",13,"#B3D7E4"));}
 if(i==3)pane.Children.Add(Caption("Кнопки управляют текущим медиаприложением Windows."));
 if(i==4)pane.Children.Add(Caption("Показывает уровень звука устройства вывода. Запись звука не ведётся."));
 if(i==6||i==8){var tb=new TextBox{Text=i==6?opt.Note:opt.Sticker,Height=110,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(6),Margin=new Thickness(5)};pane.Children.Add(tb);
 pane.Children.Add(Button("Сохранить текст",()=>{if(i==6)opt.Note=tb.Text;else opt.Sticker=tb.Text;Commit();}));}
 if(i==7){pane.Children.Add(Caption(opt.Folder));pane.Children.Add(Button("Выбрать папку",()=>{using var f=new Forms.FolderBrowserDialog{SelectedPath=opt.Folder};if(f.ShowDialog()==Forms.DialogResult.OK){opt.Folder=f.SelectedPath;Commit();Fill(i);}}));}
 }
 list.SelectionChanged+=(s,e)=>{if(list.SelectedIndex>=0)Fill(list.SelectedIndex);};list.SelectedIndex=index;
 if(!hidden){prefs=w;w.Closed+=(s,e)=>prefs=null;w.Show();}return w;
 }
 static void Tray(){
 tray=new Forms.NotifyIcon{Text="Полярный сигнал",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Launcher),Visible=true};
 var menu=new Forms.ContextMenuStrip();
 menu.Items.Add("Настройки",null,(s,e)=>Settings());
 menu.Items.Add("Редактор панели",null,(s,e)=>EditPanel());
 menu.Items.Add("Пауза / продолжить",null,(s,e)=>{opt.Pause=!opt.Pause;Commit();});
 menu.Items.Add("Выход",null,(s,e)=>Application.Current.Shutdown());
 tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Settings();
 }
}