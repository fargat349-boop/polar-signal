using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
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
 static int stTab=-1;static TextBox stXBox,stYBox;static ListBox stList;
 static void SyncPosition(int i){if(stTab==i&&stXBox!=null&&stYBox!=null){stXBox.Text=opt.X[i].ToString();stYBox.Text=opt.Y[i].ToString();}}
 static Button Button(string name,Action fn){
 var b=new Button{Content=name,FontSize=14,Padding=new Thickness(9,5,9,5),Margin=new Thickness(3),Foreground=Col("#ECF6FC"),Background=Col("#23475A"),BorderBrush=Col("#48748A"),Cursor=Cursors.Hand};
 b.Click+=(s,e)=>{try{fn();}catch(Exception ex){Notify(name,ex.Message);}};return b;}
 static void Notify(string name,string msg){
 if(tray!=null&&!testing){tray.ShowBalloonTip(4500,name,msg,Forms.ToolTipIcon.Info);}else Log(name+" "+msg);}

 // ---------- settings theme ----------
 static Brush StA(byte a,byte r,byte g,byte b){var br=new SolidColorBrush(Color.FromArgb(a,r,g,b));br.Freeze();return br;}
 static LinearGradientBrush StGrad(Color from,Color to,double angle){var g=new LinearGradientBrush(from,to,angle);g.Freeze();return g;}
 static RadialGradientBrush StGlow(Color c,double cx,double cy,double rx,double ry){
  var b=new RadialGradientBrush{MappingMode=BrushMappingMode.RelativeToBoundingBox,Center=new Point(cx,cy),GradientOrigin=new Point(cx,cy),RadiusX=rx,RadiusY=ry};
  b.GradientStops.Add(new GradientStop(c,0));b.GradientStops.Add(new GradientStop(Color.FromArgb(0,c.R,c.G,c.B),1));b.Freeze();return b;
 }
 static TextBlock StTx(string s,double size,string color,int weight=400){
  return new TextBlock{Text=s,FontSize=size,Foreground=Col(color),FontWeight=FontWeight.FromOpenTypeWeight(weight),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
 }

 const string StScrollXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
<Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='true'>
<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
<Track.Thumb><Thumb MinHeight='24'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='tb' CornerRadius='3' Background='#38FFFFFF' Margin='2,2,2,2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";

 const string StInputXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
<Setter Property='Foreground' Value='#F2FBFF'/><Setter Property='CaretBrush' Value='#90F8DC'/><Setter Property='SelectionBrush' Value='#5590F8DC'/><Setter Property='SelectionOpacity' Value='1'/>
<Setter Property='FontSize' Value='15'/><Setter Property='FontFamily' Value='Segoe UI'/>
<Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
<Border x:Name='bd' CornerRadius='11' Background='#0FFFFFFF' BorderBrush='#24FFFFFF' BorderThickness='1' Padding='13,0,13,0'>
<ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
</Border>
<ControlTemplate.Triggers>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#A690F8DC'/><Setter TargetName='bd' Property='Background' Value='#0F90F8DC'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

 const string StAreaXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
<Setter Property='Foreground' Value='#F2FBFF'/><Setter Property='CaretBrush' Value='#90F8DC'/><Setter Property='SelectionBrush' Value='#5590F8DC'/><Setter Property='SelectionOpacity' Value='1'/>
<Setter Property='FontSize' Value='15'/><Setter Property='FontFamily' Value='Segoe UI'/>
<Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
<Border x:Name='bd' CornerRadius='12' Background='#0FFFFFFF' BorderBrush='#24FFFFFF' BorderThickness='1' Padding='13,11,13,11'>
<ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Stretch' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
</Border>
<ControlTemplate.Triggers>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#A690F8DC'/><Setter TargetName='bd' Property='Background' Value='#0F90F8DC'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

 const string StSliderXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
<Setter Property='Height' Value='22'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
<Grid VerticalAlignment='Center' Background='Transparent'>
<Border Height='4' CornerRadius='2' Background='#26FFFFFF' VerticalAlignment='Center'/>
<Track x:Name='PART_Track'>
<Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='4' CornerRadius='2' Background='#90F8DC' VerticalAlignment='Center'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
<Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
<Track.Thumb><Thumb Width='16' Height='16'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='th' CornerRadius='8' Background='#F2FBFF' BorderBrush='#5FD4C2' BorderThickness='2'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='th' Property='Background' Value='#FFFFFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
</Track>
</Grid></ControlTemplate></Setter.Value></Setter></Style>";

 const string StItemXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ListBoxItem'>
<Setter Property='Foreground' Value='#CFE3EE'/><Setter Property='FontSize' Value='14.5'/>
<Setter Property='Margin' Value='0,2,0,2'/><Setter Property='Height' Value='@H@'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
<Border x:Name='bd' CornerRadius='10' Background='Transparent' BorderBrush='Transparent' BorderThickness='1' Padding='12,0'>
<ContentPresenter VerticalAlignment='Center'/>
</Border>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#12FFFFFF'/></Trigger>
<Trigger Property='IsSelected' Value='True'><Setter TargetName='bd' Property='Background' Value='#2B90F8DC'/><Setter TargetName='bd' Property='BorderBrush' Value='#8C90F8DC'/><Setter Property='Foreground' Value='#F6FCFF'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

 static Style StInputStyle,StAreaStyle,StSliderStyle;
 static Style StItemStyle(double height){
  return (Style)XamlReader.Parse(StItemXaml.Replace("@H@",height.ToString("0.#",CultureInfo.InvariantCulture)));
 }
 static TextBox StInput(string text,int height,double width=double.NaN,bool center=false){
  if(StInputStyle==null)StInputStyle=(Style)XamlReader.Parse(StInputXaml);
  return new TextBox{Text=text,Height=height,Style=StInputStyle,Width=width,TextAlignment=center?TextAlignment.Center:TextAlignment.Left};
 }
 static TextBox StArea(string text,int height){
  if(StAreaStyle==null)StAreaStyle=(Style)XamlReader.Parse(StAreaXaml);
  return new TextBox{Text=text,Height=height,Style=StAreaStyle,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap};
 }

 static Border StLight(string color,string glyph,Action click,bool enabled=true){
  var g=new TextBlock{Text=glyph,FontSize=8.5,FontWeight=FontWeight.FromOpenTypeWeight(700),Foreground=StA(0x00,0,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-0.5,0,0)};
  var b=new Border{Width=13,Height=13,CornerRadius=new CornerRadius(6.5),Background=Col(color),Margin=new Thickness(0,0,8,0),Child=g,Opacity=enabled?1:0.35,Cursor=enabled?Cursors.Hand:Cursors.Arrow};
  if(enabled){
   b.MouseEnter+=(s,e)=>{g.Foreground=StA(0x99,0,0,0);};
   b.MouseLeave+=(s,e)=>{g.Foreground=StA(0x00,0,0,0);};
   b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;};
   b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  }
  return b;
 }

 static Border StPill(string label,string glyph,Action click){
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  if(!string.IsNullOrEmpty(glyph)){var g=StTx(glyph,13,"#90F8DC",600);g.Margin=new Thickness(0,0,6,0);sp.Children.Add(g);}
  sp.Children.Add(StTx(label,13,"#E8F5FC",400));
  var normalBg=StA(0x18,255,255,255);var normalBorder=StA(0x22,255,255,255);var hoverBg=StA(0x2E,255,255,255);var hoverBorder=StA(0x66,0x90,0xF8,0xDC);
  var b=new Border{Child=sp,CornerRadius=new CornerRadius(10),Height=34,Padding=new Thickness(14,0,14,0),Background=normalBg,BorderBrush=normalBorder,BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
  b.MouseEnter+=(s,e)=>{b.Background=hoverBg;b.BorderBrush=hoverBorder;};
  b.MouseLeave+=(s,e)=>{b.Background=normalBg;b.BorderBrush=normalBorder;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  return b;
 }

 static Border StAccent(string label,Action click){
  var t=StTx(label,14,"#04242D",600);t.HorizontalAlignment=HorizontalAlignment.Center;t.VerticalAlignment=VerticalAlignment.Center;
  var normal=StGrad(Color.FromRgb(0x9E,0xF5,0xE1),Color.FromRgb(0x5F,0xD4,0xC2),90);
  var hover=StGrad(Color.FromRgb(0xBA,0xFF,0xEE),Color.FromRgb(0x76,0xE6,0xD4),90);
  var b=new Border{Child=t,CornerRadius=new CornerRadius(12),Height=36,Padding=new Thickness(22,0,22,0),Background=normal,BorderBrush=StA(0x66,255,255,255),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
  b.MouseEnter+=(s,e)=>{b.Background=hover;};
  b.MouseLeave+=(s,e)=>{b.Background=normal;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  return b;
 }

 static Border StCheck(string label,bool value,Action<bool> apply){
  bool on=value;
  var mark=new TextBlock{Text="✓",FontSize=11.5,FontWeight=FontWeight.FromOpenTypeWeight(700),Foreground=Col("#04242D"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-1,0,0)};
  var box=new Border{Width=18,Height=18,CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),Child=mark};
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};sp.Children.Add(box);sp.Children.Add(StTx(label,14,"#E8F5FC"));
  var row=new Border{Child=sp,CornerRadius=new CornerRadius(11),Height=42,Padding=new Thickness(12,0,12,0),Background=StA(0x0D,255,255,255),BorderBrush=StA(0x14,255,255,255),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
  Action paint=()=>{
   if(on){box.Background=StGrad(Color.FromRgb(0x9E,0xF5,0xE1),Color.FromRgb(0x5F,0xD4,0xC2),90);box.BorderBrush=Col("#90F8DC");mark.Visibility=Visibility.Visible;}
   else{box.Background=Brushes.Transparent;box.BorderBrush=StA(0x59,255,255,255);mark.Visibility=Visibility.Hidden;}
  };
  paint();
  row.MouseEnter+=(s,e)=>{row.BorderBrush=StA(0x66,0x90,0xF8,0xDC);};
  row.MouseLeave+=(s,e)=>{row.BorderBrush=StA(0x14,255,255,255);};
  row.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;bool next=!on;try{apply(next);on=next;paint();}catch(Exception ex){Notify("Настройки",ex.Message);}};
  return row;
 }

 static Border StChip(string label,bool value,Action<bool> apply){
  bool on=value;
  var mark=new TextBlock{Text="✓",FontSize=9.5,FontWeight=FontWeight.FromOpenTypeWeight(700),Foreground=Col("#04242D"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-0.5,0,0)};
  var box=new Border{Width=14,Height=14,CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0),Child=mark};
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};sp.Children.Add(box);sp.Children.Add(StTx(label,13,"#E8F5FC"));
  var row=new Border{Child=sp,CornerRadius=new CornerRadius(10),Height=32,Padding=new Thickness(12,0,13,0),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
  Action paint=()=>{
   if(on){row.Background=StA(0x2B,0x90,0xF8,0xDC);row.BorderBrush=StA(0x8C,0x90,0xF8,0xDC);box.Background=Col("#90F8DC");box.BorderBrush=Col("#90F8DC");mark.Visibility=Visibility.Visible;}
   else{row.Background=StA(0x14,255,255,255);row.BorderBrush=StA(0x22,255,255,255);box.Background=Brushes.Transparent;box.BorderBrush=StA(0x59,255,255,255);mark.Visibility=Visibility.Hidden;}
  };
  paint();
  row.MouseEnter+=(s,e)=>{row.BorderBrush=StA(0x66,0x90,0xF8,0xDC);};
  row.MouseLeave+=(s,e)=>{if(!on)row.BorderBrush=StA(0x22,255,255,255);else row.BorderBrush=StA(0x8C,0x90,0xF8,0xDC);};
  row.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;bool next=!on;try{apply(next);on=next;paint();}catch(Exception ex){Notify("Настройки",ex.Message);}};
  return row;
 }

 static Window Settings(int index=-1,bool hidden=false){
 if(!hidden&&prefs!=null){
  if(index>=0&&stList!=null&&index<stList.Items.Count)stList.SelectedIndex=index;
  if(prefs.WindowState==WindowState.Minimized)prefs.WindowState=WindowState.Normal;
  prefs.Activate();return prefs;
 }
 var w=new Window{Title="Полярный сигнал — Настройки",Width=900,Height=820,WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,FontFamily=new FontFamily("Segoe UI"),UseLayoutRounding=true,SnapsToDevicePixels=true};
 TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
 ImageSource appIcon=null;
 try{using var ico=System.Drawing.Icon.ExtractAssociatedIcon(Launcher);if(ico!=null)appIcon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());}catch{}
 if(appIcon!=null)w.Icon=appIcon;
 w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;w.Close();}};

 var outer=new Grid{Margin=new Thickness(22)};
 w.Content=outer;
 var shade=new Border{CornerRadius=new CornerRadius(20),Background=StGrad(Color.FromRgb(0x12,0x2A,0x3F),Color.FromRgb(0x07,0x12,0x1F),125)};
 shade.Effect=new DropShadowEffect{BlurRadius=40,ShadowDepth=0,Direction=270,Opacity=0.62,Color=Colors.Black};
 outer.Children.Add(shade);
 outer.Children.Add(new Border{CornerRadius=new CornerRadius(20),IsHitTestVisible=false,Background=StGlow(Color.FromArgb(0x3A,0x5F,0xE0,0xCF),0.10,0.0,0.62,0.72)});
 outer.Children.Add(new Border{CornerRadius=new CornerRadius(20),IsHitTestVisible=false,Background=StGlow(Color.FromArgb(0x2E,0x3C,0x8E,0xD8),0.96,1.0,0.55,0.62)});
 outer.Children.Add(new Border{CornerRadius=new CornerRadius(20),BorderBrush=StA(0x3A,0xC4,0xE8,0xF4),BorderThickness=new Thickness(1),IsHitTestVisible=false});

 var dock=new DockPanel{Margin=new Thickness(2)};
 outer.Children.Add(dock);

 // title bar
 var title=new Grid{Height=46,Background=Brushes.Transparent};
 title.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed){try{w.DragMove();}catch{}}};
 var lights=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0)};
 lights.Children.Add(StLight("#FF5F57","✕",()=>w.Close()));
 lights.Children.Add(StLight("#FEBC2E","−",()=>{w.WindowState=WindowState.Minimized;}));
 lights.Children.Add(StLight("#28C840","+",null,false));
 title.Children.Add(lights);
 var titleRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
 if(appIcon!=null)titleRow.Children.Add(new Image{Source=appIcon,Width=17,Height=17,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
 titleRow.Children.Add(StTx("Настройки",14,"#EDF8FD",600));
 title.Children.Add(titleRow);
 DockPanel.SetDock(title,System.Windows.Controls.Dock.Top);dock.Children.Add(title);
 var line=new Border{Height=1,Background=StA(0x12,255,255,255),IsHitTestVisible=false};
 DockPanel.SetDock(line,System.Windows.Controls.Dock.Top);dock.Children.Add(line);

 // header
 var header=new Grid{Margin=new Thickness(26,14,26,0)};
 var hl=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
 hl.Children.Add(StTx("Полярный сигнал",25,"#9CF4DF",600));
 var sub=StTx("Три экрана  ·  пауза в игре автоматически  ·  правый клик на панели открывает редактор",12.5,"#9FBACD");
 sub.Margin=new Thickness(0,4,0,0);hl.Children.Add(sub);
 header.Children.Add(hl);
 var editorBtn=StPill("Редактор панели","✎",EditPanel);
 editorBtn.HorizontalAlignment=HorizontalAlignment.Right;editorBtn.Margin=new Thickness(0);
 header.Children.Add(editorBtn);
 DockPanel.SetDock(header,System.Windows.Controls.Dock.Top);dock.Children.Add(header);

 // quick toggles
 var chips=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(26,12,26,10)};
 chips.Children.Add(StChip("При входе в Windows",Startup(),SetStartup));
 chips.Children.Add(StChip("Пауза обоев",opt.Pause,v=>{opt.Pause=v;Commit();}));
 chips.Children.Add(StChip("Строка меню",opt.ShowBar,v=>{opt.ShowBar=v;Commit();}));
 DockPanel.SetDock(chips,System.Windows.Controls.Dock.Top);dock.Children.Add(chips);

 // footer
 var footer=new Grid{Margin=new Thickness(26,8,26,14)};
 footer.Children.Add(StTx("Виджеты можно перетаскивать мышью на рабочем столе  ·  изменения сохраняются автоматически",12.5,"#6E8CA0"));
 var done=StAccent("Готово",()=>w.Close());done.HorizontalAlignment=HorizontalAlignment.Right;footer.Children.Add(done);
 DockPanel.SetDock(footer,System.Windows.Controls.Dock.Bottom);dock.Children.Add(footer);

 // main: tabs + page
 var main=new Grid{Margin=new Thickness(26,0,26,0)};
 main.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(196)});
 main.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
 main.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
 var navCard=new Border{CornerRadius=new CornerRadius(16),Background=StA(0x66,0x04,0x0F,0x1A),BorderBrush=StA(0x1F,255,255,255),BorderThickness=new Thickness(1),Padding=new Thickness(8)};
 var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),FocusVisualStyle=null,ItemContainerStyle=StItemStyle(42)};stList=list;
 ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
 foreach(var n in titlesRU)list.Items.Add(n);
 navCard.Child=list;Grid.SetColumn(navCard,0);main.Children.Add(navCard);
 var contentCard=new Border{CornerRadius=new CornerRadius(16),Background=StA(0x66,0x04,0x0F,0x1A),BorderBrush=StA(0x1F,255,255,255),BorderThickness=new Thickness(1)};
 var pane=new StackPanel{Margin=new Thickness(24,14,10,14)};
 var scroll=new ScrollViewer{Content=pane,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,FocusVisualStyle=null,Margin=new Thickness(0,0,4,0)};
 try{scroll.Resources[typeof(ScrollBar)]=(Style)XamlReader.Parse(StScrollXaml);}catch{}
 contentCard.Child=scroll;Grid.SetColumn(contentCard,2);main.Children.Add(contentCard);
 dock.Children.Add(main);

 FrameworkElement StFontPicker(){
  var label=StTx(opt.Font,15,"#F2FBFF");
  var arrow=StTx("▾",12,"#90F8DC",600);arrow.Margin=new Thickness(10,0,0,0);
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};sp.Children.Add(label);sp.Children.Add(arrow);
  var btn=new Border{Child=sp,Height=40,CornerRadius=new CornerRadius(11),Background=StA(0x0F,255,255,255),BorderBrush=StA(0x24,255,255,255),BorderThickness=new Thickness(1),Padding=new Thickness(14,0,14,0),Cursor=Cursors.Hand};
  string[] all=Fonts.SystemFontFamilies.Select(z=>z.Source).Distinct().OrderBy(z=>z,StringComparer.CurrentCultureIgnoreCase).ToArray();
  var search=StInput("",36);search.Margin=new Thickness(4,4,4,8);
  var flist=new ListBox{Height=236,Background=Brushes.Transparent,BorderThickness=new Thickness(0),FocusVisualStyle=null,ItemContainerStyle=StItemStyle(34),FontSize=14};
  ScrollViewer.SetHorizontalScrollBarVisibility(flist,ScrollBarVisibility.Disabled);ScrollViewer.SetVerticalScrollBarVisibility(flist,ScrollBarVisibility.Auto);
  try{flist.Resources[typeof(ScrollBar)]=(Style)XamlReader.Parse(StScrollXaml);}catch{}
  void Filter(){string q=(search.Text??"").Trim();flist.Items.Clear();foreach(var f in all)if(q.Length==0||f.IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0)flist.Items.Add(f);}
  Filter();
  var inner=new DockPanel();
  var top=new StackPanel();DockPanel.SetDock(top,System.Windows.Controls.Dock.Top);
  var sc=StTx("Поиск шрифта",12,"#9FBACD");sc.Margin=new Thickness(4,2,4,6);top.Children.Add(sc);top.Children.Add(search);inner.Children.Add(top);
  inner.Children.Add(flist);
  var card=new Border{Width=290,CornerRadius=new CornerRadius(14),Background=StA(0xFA,0x12,0x29,0x3E),BorderBrush=StA(0x91,0xB1,0xDE,0xE7),BorderThickness=new Thickness(1.3),Padding=new Thickness(8),Child=inner};
  card.Effect=new DropShadowEffect{BlurRadius=26,ShadowDepth=0,Direction=270,Opacity=0.55,Color=Colors.Black};
  var popup=new Popup{PlacementTarget=btn,Placement=PlacementMode.Bottom,VerticalOffset=6,StaysOpen=false,AllowsTransparency=true,Child=card};
  search.TextChanged+=(s,e)=>Filter();
  flist.SelectionChanged+=(s,e)=>{if(flist.SelectedItem is string f){opt.Font=f;Commit();label.Text=f;popup.IsOpen=false;}};
  popup.Opened+=(s,e)=>{search.Text="";Filter();try{flist.ScrollIntoView(opt.Font);}catch{}search.Focus();};
  btn.MouseEnter+=(s,e)=>{btn.BorderBrush=StA(0x66,0x90,0xF8,0xDC);};
  btn.MouseLeave+=(s,e)=>{btn.BorderBrush=StA(0x24,255,255,255);};
  btn.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;popup.IsOpen=true;};
  btn.Unloaded+=(s,e)=>{popup.IsOpen=false;};
  return btn;
 }

 void Fill(int i){
  pane.Children.Clear();
  var head=new StackPanel();
  head.Children.Add(StTx(titlesRU[i],22,"#F2FBFF",600));
  head.Children.Add(new Border{Width=26,Height=3,CornerRadius=new CornerRadius(1.5),Background=Col("#90F8DC"),HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,0)});
  string[] notes={
   "Как показывать часы на рабочем столе.",
   "Первый день недели — понедельник, текущий день подсвечивается автоматически.",
   "Данные Open-Meteo по координатам из Defaults\\city.json. Без сети показывается последний прогноз.",
   "Кнопки управляют текущим медиаприложением Windows.",
   "Уровень звука устройства вывода. Запись звука не ведётся.",
   "Загрузка процессора и памяти в реальном времени.",
   "Текст заметки на рабочем столе.",
   "Папка и список файлов на рабочем столе.",
   "Короткая надпись-стикер на рабочем столе."};
  var note=StTx(notes[i],13,"#9FBACD");note.TextWrapping=TextWrapping.Wrap;note.TextTrimming=TextTrimming.None;note.Margin=new Thickness(0,8,6,10);head.Children.Add(note);
  pane.Children.Add(head);

  pane.Children.Add(StCheck("Показывать на рабочем столе",opt.Shown[i],v=>{opt.Shown[i]=v;Commit();}));

  var pos=new Border{CornerRadius=new CornerRadius(12),Background=StA(0x0D,255,255,255),BorderBrush=StA(0x14,255,255,255),BorderThickness=new Thickness(1),Padding=new Thickness(12,10,12,10),Margin=new Thickness(0,10,0,0)};
  var pg=new Grid();
  for(int c=0;c<4;c++)pg.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  pg.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  TextBox Coord(int col,string cap,int val){
   var sp=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,10,0)};
   var l=StTx(cap,12,"#9FBACD",600);l.Margin=new Thickness(2,0,0,4);sp.Children.Add(l);
   var tb=StInput(val.ToString(),36,82,true);sp.Children.Add(tb);Grid.SetColumn(sp,col);pg.Children.Add(sp);return tb;
  }
  var x=Coord(0,"X",opt.X[i]);var y=Coord(1,"Y",opt.Y[i]);stTab=i;stXBox=x;stYBox=y;
  var move=StPill("Переместить",null,()=>{
   if(!int.TryParse(x.Text,out var nx)||!int.TryParse(y.Text,out var ny)||!Forms.Screen.AllScreens.Any(d=>d.WorkingArea.Contains(nx+30,ny+30)))throw new Exception("Укажите координаты на одном из трёх экранов.");
   opt.X[i]=nx;opt.Y[i]=ny;Commit();});
  move.VerticalAlignment=VerticalAlignment.Bottom;Grid.SetColumn(move,2);pg.Children.Add(move);
  var reset=StPill("Исходное",null,()=>{var baseline=new Options();opt.X[i]=baseline.X[i];opt.Y[i]=baseline.Y[i];opt.Scale[i]=baseline.Scale[i];opt.Opacity[i]=baseline.Opacity[i];Commit();Fill(i);});
  reset.VerticalAlignment=VerticalAlignment.Bottom;reset.Margin=new Thickness(0);Grid.SetColumn(reset,3);pg.Children.Add(reset);
  pos.Child=pg;pane.Children.Add(pos);

  void Bar(string name,double current,double min,double max,Action<double> fn){
   var headRow=new Grid{Margin=new Thickness(0,12,0,0)};
   headRow.Children.Add(StTx(name,13.5,"#B7D0E0"));
   var valueText=StTx(Math.Round(current*100)+" %",13,"#90F8DC",600);valueText.HorizontalAlignment=HorizontalAlignment.Right;headRow.Children.Add(valueText);
   pane.Children.Add(headRow);
   if(StSliderStyle==null)StSliderStyle=(Style)XamlReader.Parse(StSliderXaml);
   var slide=new Slider{Minimum=min,Maximum=max,TickFrequency=.01,IsSnapToTickEnabled=true,Value=current,Style=StSliderStyle,Margin=new Thickness(0,6,0,0)};
   var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(280)};
   delay.Tick+=(o,e)=>{delay.Stop();fn(slide.Value);Commit();};
   slide.ValueChanged+=(z,e)=>{valueText.Text=Math.Round(slide.Value*100)+" %";delay.Stop();delay.Start();};
   pane.Children.Add(slide);
  }
  Bar("Размер",opt.Scale[i],.35,1.8,v=>opt.Scale[i]=v);
  Bar("Непрозрачность",opt.Opacity[i],.18,1,v=>opt.Opacity[i]=v);

  if(i==0){
   var flags=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,14,0,0)};
   flags.Children.Add(StChip("Секунды",opt.Seconds,v=>{opt.Seconds=v;Commit();}));
   flags.Children.Add(StChip("12 ч · AM/PM",opt.AmPm,v=>{opt.AmPm=v;Commit();}));
   flags.Children.Add(StChip("Дата",opt.Date,v=>{opt.Date=v;Commit();}));
   pane.Children.Add(flags);
   var fl=StTx("Шрифт цифр",13.5,"#B7D0E0");fl.Margin=new Thickness(0,16,0,0);pane.Children.Add(fl);
   var fp=StFontPicker();fp.Margin=new Thickness(0,8,0,0);fp.HorizontalAlignment=HorizontalAlignment.Left;pane.Children.Add(fp);
  }
  if(i==2){
   var tile=new Border{CornerRadius=new CornerRadius(12),Background=StGrad(Color.FromArgb(0x33,0x5F,0xE0,0xCF),Color.FromArgb(0x0D,0x3C,0x8E,0xD8),90),BorderBrush=StA(0x33,0x90,0xF8,0xDC),BorderThickness=new Thickness(1),Padding=new Thickness(16,12,16,12),Margin=new Thickness(0,10,0,0)};
   var g=new Grid();
   var l=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   l.Children.Add(StTx(cityName,15,"#F2FBFF",600));
   var cnd=StTx(temperature==""?"Нет данных":condition,13,"#9FBACD");cnd.Margin=new Thickness(0,3,0,0);l.Children.Add(cnd);
   g.Children.Add(l);
   var temp=StTx(temperature==""?"—":temperature,30,"#F2FBFF",600);temp.HorizontalAlignment=HorizontalAlignment.Right;temp.VerticalAlignment=VerticalAlignment.Center;g.Children.Add(temp);
   tile.Child=g;pane.Children.Add(tile);
   var f=StCheck("Показывать °F вместо °C",opt.Fahrenheit,v=>{opt.Fahrenheit=v;Commit();Fill(i);});f.Margin=new Thickness(0,10,0,0);pane.Children.Add(f);
   var refresh=StPill("Обновить погоду","↻",async()=>{await Fetch(true);Fill(2);});refresh.HorizontalAlignment=HorizontalAlignment.Left;refresh.Margin=new Thickness(0,10,0,0);pane.Children.Add(refresh);
  }
  if(i==6||i==8){
   var tb=StArea(i==6?opt.Note:opt.Sticker,118);tb.Margin=new Thickness(0,10,0,0);pane.Children.Add(tb);
   var save=StAccent("Сохранить текст",()=>{if(i==6)opt.Note=tb.Text;else opt.Sticker=tb.Text;Commit();});save.HorizontalAlignment=HorizontalAlignment.Left;save.Margin=new Thickness(0,12,0,0);pane.Children.Add(save);
  }
  if(i==7){
   var pathBorder=new Border{CornerRadius=new CornerRadius(11),Background=StA(0x0D,255,255,255),BorderBrush=StA(0x1F,255,255,255),BorderThickness=new Thickness(1),Padding=new Thickness(14,11,14,11),Margin=new Thickness(0,10,0,0)};
   var pt=StTx(opt.Folder,13.5,"#DFEEF8");pathBorder.Child=pt;pane.Children.Add(pathBorder);
   var pick=StPill("Выбрать папку","▸",()=>{using var f=new Forms.FolderBrowserDialog{SelectedPath=opt.Folder};if(f.ShowDialog()==Forms.DialogResult.OK){opt.Folder=f.SelectedPath;Commit();Fill(i);}});
   pick.HorizontalAlignment=HorizontalAlignment.Left;pick.Margin=new Thickness(0,10,0,0);pane.Children.Add(pick);
  }
 }
 list.SelectionChanged+=(s,e)=>{if(list.SelectedIndex>=0)Fill(list.SelectedIndex);};
 list.SelectedIndex=index<0?0:Math.Max(0,Math.Min(index,titlesRU.Length-1));
 if(!hidden){prefs=w;w.Closed+=(s,e)=>{prefs=null;stList=null;stTab=-1;stXBox=null;stYBox=null;};w.Show();}return w;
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
