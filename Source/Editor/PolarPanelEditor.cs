using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Shapes = System.Windows.Shapes;

namespace PolarSignal.Editor {

public class Entry {
 public string id{get;set;}
 public string label{get;set;}
 public string target{get;set;}
 public string args{get;set;}
 public string workingDirectory{get;set;}
 public string icon{get;set;}
}

public class PanelData {
 public int version{get;set;}
 public List<Entry> items{get;set;}
}

public class PanelStore {
 static readonly string[] Ids={"widget-clock","widget-calendar","widget-weather"};
 static readonly string[] WidgetIds={"widget:clock","widget:calendar","widget:weather"};
 static readonly string[] WidgetNames={"Часы","Календарь","Погода"};
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
 string root,file;
 byte[] defaults,original;
 public List<Entry> Items{get;set;}
 public string Warning{get;set;}="";
 public string LastBackup{get;set;}="";
 public string FilePath=>file;

 public PanelStore(string root,string target){
  this.root=root;
  file=target.EndsWith(".json",StringComparison.OrdinalIgnoreCase)?target:Path.Combine(target,"panel.json");
  var defaultsPath=Path.Combine(root,"panel.defaults.json");
  Check(System.IO.File.Exists(defaultsPath),"Не найден файл исходной панели: "+defaultsPath);
  defaults=System.IO.File.ReadAllBytes(defaultsPath);
  original=System.IO.File.Exists(file)?System.IO.File.ReadAllBytes(file):null;
  if(original!=null){
   try{Items=Parse(original).items;}
   catch(Exception ex){Warning="Файл панели не прочитан ("+ex.Message+") — показаны исходные значки.";Items=Defaults();original=null;}
  }else Items=Defaults();
 }

 public static string WidgetName(int i)=>WidgetNames[i];
 public static string WidgetTarget(int i)=>WidgetIds[i];

 static byte[] Strip(byte[] b){if(b!=null&&b.Length>=3&&b[0]==0xEF&&b[1]==0xBB&&b[2]==0xBF)return b.Skip(3).ToArray();return b;}

 PanelData Parse(byte[] bytes){
  var text=Utf8.GetString(Strip(bytes));
  PanelData data;
  try{data=new JavaScriptSerializer().Deserialize<PanelData>(text);}
  catch(Exception ex){throw new InvalidDataException("Проверьте список кнопок",ex);}
  if(data==null||data.version!=1||data.items==null||data.items.Any(x=>x==null||string.IsNullOrWhiteSpace(x.target)))throw new InvalidDataException("Проверьте список кнопок");
  foreach(var e in data.items){e.id=e.id??"";e.label=e.label??"";e.target=e.target??"";e.args=e.args??"";e.workingDirectory=e.workingDirectory??"";e.icon=e.icon??"";}
  return data;
 }

 public List<Entry> DefaultItems()=>Defaults().Select(Clone).ToList();
 List<Entry> Defaults()=>Parse(defaults).items;

 public Entry Clone(Entry e)=>new Entry{id=e.id,label=e.label,target=e.target,args=e.args,workingDirectory=e.workingDirectory,icon=e.icon};
 static bool Same(Entry a,Entry b)=>string.Equals(a.target??"",b.target??"",StringComparison.OrdinalIgnoreCase)&&string.Equals(a.args??"",b.args??"",StringComparison.Ordinal);

 void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}

 public bool HasWidget(int i){var t=WidgetIds[i];return Items.Any(x=>string.Equals(x.target??"",t,StringComparison.OrdinalIgnoreCase));}
 public bool HasDefault(int i){var d=Defaults()[i];return Items.Any(x=>Same(x,d));}

 public void AddWidget(int i){
  if(i<0||i>=WidgetIds.Length)throw new ArgumentOutOfRangeException("i");
  Check(!HasWidget(i),"Виджет «"+WidgetNames[i]+"» уже на панели.");
  Items.Add(new Entry{id=Ids[i],label=WidgetNames[i],target=WidgetIds[i],args="",workingDirectory="",icon=""});
 }

 public void AddDefault(int i){
  var list=Defaults();
  if(i<0||i>=list.Count)throw new ArgumentOutOfRangeException("i");
  Check(!HasDefault(i),"«"+list[i].label+"» уже на панели.");
  Items.Add(Clone(list[i]));
 }

 public string Display(Entry e){
  if(e==null)return "";
  var t=e.target??"";
  if(t.StartsWith("widget:",StringComparison.OrdinalIgnoreCase))return "Виджет рабочего стола";
  return t;
 }

 string Full(string p){p=Environment.ExpandEnvironmentVariables(p??"");return Path.IsPathRooted(p)?p:Path.Combine(root,p);}

 public bool Available(Entry e){
  if(e==null)return false;
  var t=e.target??"";
  if(t.StartsWith("widget:",StringComparison.OrdinalIgnoreCase))return true;
  if(string.IsNullOrWhiteSpace(t))return false;
  try{var p=Full(t);return System.IO.File.Exists(p)||Directory.Exists(p);}catch{return false;}
 }

 string NewId(string label){
  string baseId;
  if(!string.IsNullOrWhiteSpace(label)){
   var sb=new StringBuilder();
   foreach(var ch in label.ToLowerInvariant()){
    if(char.IsLetterOrDigit(ch))sb.Append(ch);
    else if(sb.Length>0&&sb[sb.Length-1]!='-')sb.Append('-');
   }
   baseId=sb.ToString().Trim('-');
   if(baseId.Length>18)baseId=baseId.Substring(0,18).Trim('-');
  }else baseId="item";
  if(baseId.Length==0)baseId="item";
  string id=baseId;int n=2;
  while(Items.Any(x=>string.Equals(x.id,id,StringComparison.OrdinalIgnoreCase))||Ids.Any(x=>string.Equals(x,id,StringComparison.OrdinalIgnoreCase)))id=baseId+"-"+(n++);
  return id;
 }

 public void AddPaths(IEnumerable<string> paths,int where){
  if(paths==null)throw new ArgumentNullException("paths");
  if(where<0||where>Items.Count)where=Items.Count;
  int added=0,skipped=0;
  foreach(var raw in paths){
   if(string.IsNullOrWhiteSpace(raw))continue;
   string path=raw.Trim();
   Entry e=null;
   if(Directory.Exists(path)){
    string label=Path.GetFileName(path.TrimEnd('\\','/'));
    if(string.IsNullOrEmpty(label))label=path;
    e=new Entry{label=label,target=path,args="",workingDirectory="",icon=""};
   }else if(System.IO.File.Exists(path)){
    e=new Entry{label=Path.GetFileNameWithoutExtension(path),target=path,args="",workingDirectory="",icon=""};
   }else continue;
   if(Items.Any(x=>Same(x,e))){skipped++;continue;}
   e.id=NewId(e.label);
   Items.Insert(where+added,e);added++;
  }
  if(added==0)throw new InvalidOperationException(skipped>0?"Эти элементы уже есть на панели.":"Не удалось добавить выбранные элементы.");
 }

 public void Move(int from,int to){
  if(from<0||from>=Items.Count||Items.Count==0)return;
  if(to<0)to=0;
  if(to>Items.Count-1)to=Items.Count-1;
  if(from==to)return;
  var e=Items[from];Items.RemoveAt(from);Items.Insert(to,e);
 }

 public void Remove(int index){if(index>=0&&index<Items.Count)Items.RemoveAt(index);}

 public void Reset(){Items=Defaults().Select(Clone).ToList();Warning="";}

 public void CheckRevision(){
  if(original==null)return;
  try{
   if(!System.IO.File.Exists(file)){Warning="Файл панели удалён с диска — при сохранении он будет создан заново.";return;}
   var now=System.IO.File.ReadAllBytes(file);
   if(!now.SequenceEqual(original))Warning="Файл панели изменён вне редактора — при сохранении будет сделана резервная копия.";
  }catch(Exception ex){Warning=ex.Message;}
 }

 public void Save(){
  Check(Items!=null&&Items.Count>0,"На панели нет ни одного значка — добавьте хотя бы один.");
  foreach(var e in Items)Check(e!=null&&!string.IsNullOrWhiteSpace(e.target),"Проверьте список кнопок");
  var bytes=Utf8.GetBytes(Serialize());
  var dir=Path.GetDirectoryName(file);
  if(string.IsNullOrEmpty(dir))dir=".";
  Directory.CreateDirectory(dir);
  LastBackup="";
  if(System.IO.File.Exists(file)){
   try{
    var backupDir=Path.Combine(dir,"panel-backups");
    Directory.CreateDirectory(backupDir);
    var backup=Path.Combine(backupDir,"panel-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+".json");
    System.IO.File.Copy(file,backup,false);
    LastBackup=backup;
   }catch{}
  }
  var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  System.IO.File.WriteAllBytes(tmp,bytes);
  if(System.IO.File.Exists(file)){
   try{System.IO.File.Replace(tmp,file,null);}
   catch{System.IO.File.Copy(tmp,file,true);try{System.IO.File.Delete(tmp);}catch{}}
  }else System.IO.File.Move(tmp,file);
  original=bytes;Warning="";
 }

 public string Serialize(){
  var sb=new StringBuilder();
  sb.Append("{\n  \"version\": 1,\n  \"items\": [\n");
  for(int i=0;i<Items.Count;i++){
   var e=Items[i];
   sb.Append("    {\"id\":").Append(J(e.id)).Append(",\"label\":").Append(J(e.label)).Append(",\"target\":").Append(J(e.target)).Append(",\"args\":").Append(J(e.args)).Append(",\"workingDirectory\":").Append(J(e.workingDirectory)).Append(",\"icon\":").Append(J(e.icon)).Append("}");
   sb.Append(i<Items.Count-1?",\n":"\n");
  }
  sb.Append("  ]\n}\n");
  return sb.ToString();
 }

 static string J(string s){
  var sb=new StringBuilder("\"");
  foreach(char c in s??""){
   switch(c){
    case '"':sb.Append("\\\"");break;
    case '\\':sb.Append("\\\\");break;
    case '\n':sb.Append("\\n");break;
    case '\r':sb.Append("\\r");break;
    case '\t':sb.Append("\\t");break;
    default:
     if(c<0x20)sb.Append("\\u").Append(((int)c).ToString("x4"));
     else sb.Append(c);
     break;
   }
  }
  return sb.Append('"').ToString();
 }
}

public class DialogOwner : System.Windows.Forms.IWin32Window {
 public IntPtr Handle{get;set;}
}

public class EditorWindow : Window {
 const string ScrollXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
<Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
<Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='true'>
<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
<Track.Thumb><Thumb MinHeight='24'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='tb' CornerRadius='3' Background='#38FFFFFF' Margin='2,2,2,2'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
</Track></Grid></ControlTemplate></Setter.Value></Setter></Style>";

 const string MenuXaml=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ContextMenu'>
<Border CornerRadius='12' Background='#FA112B3C' BorderBrush='#91BDE7F7' BorderThickness='1.3' Padding='6'>
<StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/>
</Border></ControlTemplate>";

 const string MenuItemXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
<Setter Property='Foreground' Value='#ECF7FC'/><Setter Property='FontSize' Value='13.5'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
<Border x:Name='bd' CornerRadius='7' Padding='10,7' Background='Transparent'><ContentPresenter ContentSource='Header'/></Border>
<ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Background' Value='#3390F8DC'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.42'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

 const string InputXaml=@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>
<Setter Property='Foreground' Value='#F2FBFF'/><Setter Property='CaretBrush' Value='#90F8DC'/><Setter Property='SelectionBrush' Value='#5590F8DC'/><Setter Property='SelectionOpacity' Value='1'/>
<Setter Property='FontSize' Value='16'/><Setter Property='FontFamily' Value='Segoe UI'/>
<Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
<Border x:Name='bd' CornerRadius='11' Background='#0FFFFFFF' BorderBrush='#24FFFFFF' BorderThickness='1' Padding='14,0,14,0'>
<ScrollViewer x:Name='PART_ContentHost' VerticalAlignment='Center' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Hidden'/>
</Border>
<ControlTemplate.Triggers>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#A690F8DC'/><Setter TargetName='bd' Property='Background' Value='#0F90F8DC'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";

 string root;
 PanelStore store;
 ListBox list;
 TextBlock status;
 Border upBtn,downBtn,removeBtn,editBtn;
 string editIconPath="";
 int editIndex=-1;
 Style inputStyle;
 TextBox editName,editTarget,editArgs,editWork;
 TextBlock editSub,editIconText,editHint;
 Image editIconHeader,editIconRow;
 Grid editOverlay;
 StackPanel previewRow;
 static readonly CultureInfo Ru=new CultureInfo("ru-RU");
 static readonly Dictionary<string,ImageSource> iconCache=new Dictionary<string,ImageSource>();

 public EditorWindow(string root,string dirOrFile){
  this.root=root;
  Title="Полярный сигнал — Настроить панель";
  Width=1000;Height=880;
  WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
  ResizeMode=ResizeMode.NoResize;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  FontFamily=new FontFamily("Segoe UI");
  UseLayoutRounding=true;SnapsToDevicePixels=true;
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  try{var exe=Path.Combine(root,"PolarSignal.exe");if(File.Exists(exe)){using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(exe)){if(ico!=null)Icon=FromIcon(ico);}}}catch{}
  store=new PanelStore(root,dirOrFile);
  Build();
  Refresh(-1);
  if(!string.IsNullOrEmpty(store.Warning)){status.Text=store.Warning;status.Foreground=B("#FFD9A6");}
  PreviewKeyDown+=(s,e)=>{
   if(editOverlay!=null&&editOverlay.Visibility==Visibility.Visible){
    if(e.Key==Key.Escape){e.Handled=true;CloseEdit();}
    else if(e.Key==Key.Enter){e.Handled=true;ApplyEdit();}
    return;
   }
   if(e.Key==Key.Escape){e.Handled=true;Close();}
   else if(e.Key==Key.S&&(Keyboard.Modifiers&ModifierKeys.Control)!=0){e.Handled=true;Save();}
   else if(e.Key==Key.Delete&&list.IsKeyboardFocusWithin){e.Handled=true;RemoveSelected();}
  };
 }

 // ---------- palette helpers ----------
 static Brush SB(byte a,byte r,byte g,byte b){var br=new SolidColorBrush(Color.FromArgb(a,r,g,b));br.Freeze();return br;}
 static Brush B(string hex){var br=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));br.Freeze();return br;}
 static LinearGradientBrush Grad(Color from,Color to,double angle){var g=new LinearGradientBrush(from,to,angle);g.Freeze();return g;}
 static RadialGradientBrush Glow(Color c,double cx,double cy,double rx,double ry){
  var b=new RadialGradientBrush{MappingMode=BrushMappingMode.RelativeToBoundingBox,Center=new Point(cx,cy),GradientOrigin=new Point(cx,cy),RadiusX=rx,RadiusY=ry};
  b.GradientStops.Add(new GradientStop(c,0));b.GradientStops.Add(new GradientStop(Color.FromArgb(0,c.R,c.G,c.B),1));b.Freeze();return b;
 }
 static TextBlock Tx(string s,double size,string color,int weight=400){
  return new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=FontWeight.FromOpenTypeWeight(weight),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
 }

 // ---------- layout ----------
 void Build(){
  var outer=new Grid{Margin=new Thickness(22)};
  Content=outer;

  var shade=new Border{CornerRadius=new CornerRadius(18),Background=Grad(Color.FromRgb(0x12,0x2A,0x3F),Color.FromRgb(0x07,0x12,0x1F),125)};
  shade.Effect=new DropShadowEffect{BlurRadius=38,ShadowDepth=0,Direction=270,Opacity=0.6,Color=Colors.Black};
  outer.Children.Add(shade);
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(18),IsHitTestVisible=false,Background=Glow(Color.FromArgb(0x3A,0x5F,0xE0,0xCF),0.10,0.0,0.62,0.72)});
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(18),IsHitTestVisible=false,Background=Glow(Color.FromArgb(0x2E,0x3C,0x8E,0xD8),0.96,1.0,0.55,0.62)});
  outer.Children.Add(new Border{CornerRadius=new CornerRadius(18),BorderBrush=SB(0x3A,0xC4,0xE8,0xF4),BorderThickness=new Thickness(1),IsHitTestVisible=false});

  var dock=new DockPanel{Margin=new Thickness(2)};
  outer.Children.Add(dock);

  // title bar
  var title=new Grid{Height=46,Background=Brushes.Transparent};
  title.MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==MouseButtonState.Pressed){try{DragMove();}catch{}}};
  var lights=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,0,0)};
  lights.Children.Add(Light("#FF5F57","✕",()=>Close()));
  lights.Children.Add(Light("#FEBC2E","−",()=>{WindowState=WindowState.Minimized;}));
  lights.Children.Add(Light("#28C840","+",null,false));
  title.Children.Add(lights);
  var titleRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var appIcon=AppIcon();
  if(appIcon!=null)titleRow.Children.Add(new Image{Source=appIcon,Width=17,Height=17,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
  titleRow.Children.Add(Tx("Настроить панель",14,"#EDF8FD",600));
  title.Children.Add(titleRow);
  DockPanel.SetDock(title,Dock.Top);dock.Children.Add(title);

  var line=new Border{Height=1,Background=SB(0x12,0xFF,0xFF,0xFF),IsHitTestVisible=false};
  DockPanel.SetDock(line,Dock.Top);dock.Children.Add(line);

  var sub=Tx("Перетащите строки для смены порядка или добавьте файлы и папки из Проводника.",13,"#9FBACD");
  sub.Margin=new Thickness(26,16,26,2);
  DockPanel.SetDock(sub,Dock.Top);dock.Children.Add(sub);

  // toolbar
  var bar=new Grid{Margin=new Thickness(24,12,24,12),Height=34};
  var leftBar=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  leftBar.Children.Add(Pill("Приложение","+",AddApplications));
  leftBar.Children.Add(Pill("Папка","+",AddFolder));
  leftBar.Children.Add(Pill("Ярлык","+",AddShortcut));
  var rightBar=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
  Border widgetBtn=null,defaultsBtn=null;
  widgetBtn=Pill("Виджет ▾","◆",()=>ShowWidgetsMenu(widgetBtn));
  defaultsBtn=Pill("Исходные значки ▾",null,()=>ShowDefaultsMenu(defaultsBtn));
  defaultsBtn.Margin=new Thickness(0);
  rightBar.Children.Add(widgetBtn);rightBar.Children.Add(defaultsBtn);
  bar.Children.Add(leftBar);bar.Children.Add(rightBar);
  DockPanel.SetDock(bar,Dock.Top);dock.Children.Add(bar);

  // footer (docked bottom before the filling card)
  var footer=new StackPanel{Margin=new Thickness(26,12,26,18)};

  // live dock preview
  var cap=new Grid{Margin=new Thickness(4,0,4,6)};
  cap.Children.Add(Tx("Предпросмотр на панели",12.5,"#9FBACD",400));
  var capR=Tx("обновляется сразу",12.5,"#6E8CA0",400);capR.HorizontalAlignment=HorizontalAlignment.Right;cap.Children.Add(capR);
  previewRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var strip=new Border{Height=88,CornerRadius=new CornerRadius(22),BorderBrush=SB(0x47,0xB4,0xDC,0xF0),BorderThickness=new Thickness(1),Background=Grad(Color.FromArgb(0xBF,0x1A,0x34,0x4A),Color.FromArgb(0xD1,0x0A,0x18,0x26),90),Child=previewRow};
  footer.Children.Add(cap);
  footer.Children.Add(strip);

  var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,14,0,0)};
  upBtn=Pill("↑ Выше",null,()=>Shift(-1),true);
  downBtn=Pill("↓ Ниже",null,()=>Shift(1),true);
  removeBtn=Pill("Убрать с панели",null,()=>RemoveSelected(),true);
  editBtn=Pill("✎ Изменить…",null,()=>OpenEdit(list.SelectedIndex),true);
  actions.Children.Add(upBtn);actions.Children.Add(downBtn);actions.Children.Add(removeBtn);actions.Children.Add(editBtn);
  actions.Children.Add(new Border{Width=1,Height=18,Background=SB(0x26,0xFF,0xFF,0xFF),Margin=new Thickness(4,0,14,0),VerticalAlignment=VerticalAlignment.Center});
  actions.Children.Add(Pill("Вернуть исходные 12",null,()=>{store.Reset();Refresh(0);},true));
  footer.Children.Add(actions);

  var bottom=new Grid{Margin=new Thickness(0,12,0,0)};
  status=new TextBlock{Text="",FontSize=12.5,Foreground=B("#9FBACD"),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,Margin=new Thickness(2,0,16,0)};
  bottom.Children.Add(status);
  var commit=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  commit.Children.Add(GhostButton("Отмена",()=>Close()));
  commit.Children.Add(AccentButton("Сохранить",Save));
  bottom.Children.Add(commit);
  footer.Children.Add(bottom);
  DockPanel.SetDock(footer,Dock.Bottom);dock.Children.Add(footer);

  // list card
  var card=new Border{CornerRadius=new CornerRadius(14),Background=SB(0x66,0x04,0x0F,0x1A),BorderBrush=SB(0x1F,0xFF,0xFF,0xFF),BorderThickness=new Thickness(1),Margin=new Thickness(24,0,24,0)};
  list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(8,8,4,8),HorizontalContentAlignment=HorizontalAlignment.Stretch,FocusVisualStyle=null,ItemContainerStyle=MakeItemStyle()};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
  try{var scrollStyle=(Style)XamlReader.Parse(ScrollXaml);list.Resources[typeof(ScrollBar)]=scrollStyle;}catch{}
  list.SelectionChanged+=(s,e)=>UpdateActions();
  card.Child=list;
  dock.Children.Add(card);

  BuildSheet(outer);
  DragSetup();
  Loaded+=(s,e)=>{try{store.CheckRevision();if(!string.IsNullOrEmpty(store.Warning)&&store.Warning.StartsWith("Файл панели изменён")){status.Text=store.Warning;status.Foreground=B("#FFD9A6");}}catch{}list.Focus();};
 }

 static Style MakeItemStyle(){
  var tpl=new ControlTemplate(typeof(ListBoxItem));
  var bd=new FrameworkElementFactory(typeof(Border),"bd");
  bd.SetValue(Border.BackgroundProperty,Brushes.Transparent);
  bd.SetValue(Border.BorderBrushProperty,Brushes.Transparent);
  bd.SetValue(Border.BorderThicknessProperty,new Thickness(1));
  bd.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
  bd.SetValue(Border.MarginProperty,new Thickness(0,2,0,2));
  bd.SetValue(Border.PaddingProperty,new Thickness(10,0,10,0));
  bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
  tpl.VisualTree=bd;
  var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
  hover.Setters.Add(new Setter(Border.BackgroundProperty,SB(0x12,0xFF,0xFF,0xFF),"bd"));
  var sel=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};
  sel.Setters.Add(new Setter(Border.BackgroundProperty,SB(0x2B,0x90,0xF8,0xDC),"bd"));
  sel.Setters.Add(new Setter(Border.BorderBrushProperty,SB(0x8C,0x90,0xF8,0xDC),"bd"));
  tpl.Triggers.Add(hover);tpl.Triggers.Add(sel);
  var st=new Style(typeof(ListBoxItem));
  st.Setters.Add(new Setter(Control.TemplateProperty,tpl));
  st.Setters.Add(new Setter(Control.FocusVisualStyleProperty,null));
  st.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch));
  return st;
 }

 // ---------- widgets of the chrome ----------
 static Border Light(string color,string glyph,Action click,bool enabled=true){
  var g=new TextBlock{Text=glyph,FontSize=8.5,FontWeight=FontWeight.FromOpenTypeWeight(700),Foreground=SB(0x00,0,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,-0.5,0,0)};
  var b=new Border{Width=13,Height=13,CornerRadius=new CornerRadius(6.5),Background=B(color),Margin=new Thickness(0,0,8,0),Child=g,Opacity=enabled?1:0.35,Cursor=enabled?Cursors.Hand:Cursors.Arrow};
  if(enabled){
   b.MouseEnter+=(s,e)=>{g.Foreground=SB(0x99,0,0,0);};
   b.MouseLeave+=(s,e)=>{g.Foreground=SB(0x00,0,0,0);};
   b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;};
   b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  }
  return b;
 }

 static Border Pill(string label,string glyph,Action click,bool small=false){
  var sp=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  if(!string.IsNullOrEmpty(glyph)){
   var g=Tx(glyph,small?11.5:13,"#90F8DC",600);
   g.Margin=new Thickness(0,0,6,0);sp.Children.Add(g);
  }
  sp.Children.Add(Tx(label,small?12.5:13,"#E8F5FC",400));
  var normalBg=SB(0x18,0xFF,0xFF,0xFF);var normalBorder=SB(0x22,0xFF,0xFF,0xFF);
  var hoverBg=SB(0x2E,0xFF,0xFF,0xFF);var hoverBorder=SB(0x66,0x90,0xF8,0xDC);
  var b=new Border{Child=sp,CornerRadius=new CornerRadius(small?9:10),Height=small?30:34,Padding=small?new Thickness(11,0,11,0):new Thickness(13,0,13,0),Background=normalBg,BorderBrush=normalBorder,BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
  b.MouseEnter+=(s,e)=>{if(b.IsEnabled){b.Background=hoverBg;b.BorderBrush=hoverBorder;}};
  b.MouseLeave+=(s,e)=>{b.Background=normalBg;b.BorderBrush=normalBorder;};
  b.MouseLeftButtonUp+=(s,e)=>{if(!b.IsEnabled)return;e.Handled=true;if(click!=null)click();};
  return b;
 }

 static void Enable(Border b,bool on){b.IsEnabled=on;b.Opacity=on?1:0.38;b.Cursor=on?Cursors.Hand:Cursors.Arrow;}

 Border AccentButton(string label,Action click){
  var t=Tx(label,14,"#04242D",600);t.HorizontalAlignment=HorizontalAlignment.Center;
  var normal=Grad(Color.FromRgb(0x9E,0xF5,0xE1),Color.FromRgb(0x5F,0xD4,0xC2),90);
  var hover=Grad(Color.FromRgb(0xBA,0xFF,0xEE),Color.FromRgb(0x76,0xE6,0xD4),90);
  var b=new Border{Child=t,CornerRadius=new CornerRadius(12),Height=38,Padding=new Thickness(22,0,22,0),Background=normal,BorderBrush=SB(0x66,0xFF,0xFF,0xFF),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
  b.MouseEnter+=(s,e)=>{b.Background=hover;};
  b.MouseLeave+=(s,e)=>{b.Background=normal;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  return b;
 }

 Border GhostButton(string label,Action click){
  var t=Tx(label,14,"#DFEEF8",400);t.HorizontalAlignment=HorizontalAlignment.Center;
  var normal=SB(0x14,0xFF,0xFF,0xFF);var hover=SB(0x26,0xFF,0xFF,0xFF);
  var b=new Border{Child=t,CornerRadius=new CornerRadius(12),Height=38,Padding=new Thickness(20,0,20,0),Background=normal,BorderBrush=SB(0x24,0xFF,0xFF,0xFF),BorderThickness=new Thickness(1),Cursor=Cursors.Hand,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
  b.MouseEnter+=(s,e)=>{b.Background=hover;};
  b.MouseLeave+=(s,e)=>{b.Background=normal;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  return b;
 }

 // ---------- row list ----------
 void Refresh(int select){
  list.Items.Clear();
  for(int i=0;i<store.Items.Count;i++)list.Items.Add(MakeRow(store.Items[i]));
  if(select>=0&&select<list.Items.Count){list.SelectedIndex=select;list.ScrollIntoView(list.Items[select]);}
  else if(list.SelectedIndex>=list.Items.Count)list.SelectedIndex=list.Items.Count-1;
  UpdateActions();
  SetStatus(null);
  RefreshPreview();
 }

 string DisplayName(Entry e){
  string name=string.IsNullOrWhiteSpace(e.label)?Path.GetFileNameWithoutExtension(e.target??""):e.label;
  if(string.IsNullOrEmpty(name))name="Без названия";
  return name;
 }

 static bool IsWidget(Entry e)=>(e.target??"").StartsWith("widget:",StringComparison.OrdinalIgnoreCase);

 ListBoxItem MakeRow(Entry e){
  bool widget=IsWidget(e);
  bool ok=widget||store.Available(e);
  var g=new Grid{Height=44,Opacity=ok?1.0:0.55,IsHitTestVisible=false};
  var c0=new ColumnDefinition{Width=new GridLength(24)};
  var c1=new ColumnDefinition{Width=new GridLength(44)};
  var c2=new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)};
  var c3=new ColumnDefinition{Width=GridLength.Auto};
  g.ColumnDefinitions.Add(c0);g.ColumnDefinitions.Add(c1);g.ColumnDefinitions.Add(c2);g.ColumnDefinitions.Add(c3);
  var dots=DragDots();Grid.SetColumn(dots,0);g.Children.Add(dots);
  var icon=new Image{Source=IconFor(e,widget),Width=30,Height=30,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
  RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
  Grid.SetColumn(icon,1);g.Children.Add(icon);
  string name=DisplayName(e);
  var sp=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,10,0)};
  var title=Tx(name,14.5,"#F2FBFF",600);sp.Children.Add(title);
  var detail=Tx(store.Display(e),12,"#8AA7BA",400);detail.Margin=new Thickness(0,1,0,0);sp.Children.Add(detail);
  Grid.SetColumn(sp,2);g.Children.Add(sp);
  if(widget||!ok){
   var chip=new Border{CornerRadius=new CornerRadius(7),Padding=new Thickness(9,3,9,3),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0),Background=widget?SB(0x26,0x90,0xF8,0xDC):SB(0x26,0xFF,0xD2,0x9D),Child=Tx(widget?"виджет":"не найден",11.5,widget?"#9CF4DF":"#FFD9A6",600)};
   Grid.SetColumn(chip,3);g.Children.Add(chip);
  }
  return new ListBoxItem{Content=g,Focusable=true};
 }

 static FrameworkElement DragDots(){
  var c=new Canvas{Width=10,Height=16,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(3,0,0,0),Opacity=0.85};
  foreach(int x in new[]{2,7})foreach(int y in new[]{3,8,13}){
   var d=new Shapes.Ellipse{Width=2.4,Height=2.4,Fill=SB(0xA0,0x6F,0x94,0xAE)};
   Canvas.SetLeft(d,x);Canvas.SetTop(d,y);c.Children.Add(d);
  }
  return c;
 }

 // ---------- icons ----------
 static ImageSource FromIcon(System.Drawing.Icon ico){
  try{var src=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return src;}catch{return null;}
 }

 ImageSource AppIcon(){
  try{var exe=Path.Combine(root,"PolarSignal.exe");if(File.Exists(exe)){using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(exe)){return ico!=null?FromIcon(ico):null;}}}catch{}
  return null;
 }

 string FullPath(string p){p=Environment.ExpandEnvironmentVariables(p??"");return Path.IsPathRooted(p)?p:Path.Combine(root,p);}

 ImageSource IconFor(Entry e,bool widget){
  if(widget)return WidgetIcon(WidgetKind(e.target??""));
  string key=(e.icon??"")+"|"+(e.target??"");
  ImageSource cached;
  if(iconCache.TryGetValue(key,out cached))return cached;
  ImageSource src=null;
  try{
   if(!string.IsNullOrWhiteSpace(e.icon)){
    string iconPath=FullPath(e.icon);
    if(File.Exists(iconPath)){
     string ext=Path.GetExtension(iconPath).ToLowerInvariant();
     if(ext==".png"||ext==".jpg"||ext==".jpeg"||ext==".bmp"){
      using(var st=File.OpenRead(iconPath)){
       var bi=new BitmapImage();bi.BeginInit();bi.CacheOption=BitmapCacheOption.OnLoad;bi.DecodePixelWidth=72;bi.StreamSource=st;bi.EndInit();bi.Freeze();src=bi;
      }
     }else if(ext==".ico"){
      using(var ico=new System.Drawing.Icon(iconPath)){src=FromIcon(ico);}
     }
    }
   }
   if(src==null){
    string tgt=FullPath(e.target);
    if(Directory.Exists(tgt)){
     string folderIcon=Path.Combine(root,"Profile","App9.png");
     if(File.Exists(folderIcon)){
      using(var st=File.OpenRead(folderIcon)){
       var bi=new BitmapImage();bi.BeginInit();bi.CacheOption=BitmapCacheOption.OnLoad;bi.DecodePixelWidth=72;bi.StreamSource=st;bi.EndInit();bi.Freeze();src=bi;
      }
     }
    }else if(File.Exists(tgt)){using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(tgt)){if(ico!=null)src=FromIcon(ico);}}
   }
  }catch{src=null;}
  if(src==null)src=FallbackIcon();
  iconCache[key]=src;return src;
 }

 static string WidgetKind(string target){
  string t=(target??"").ToLowerInvariant();
  if(t.EndsWith(":clock"))return "clock";
  if(t.EndsWith(":calendar"))return "calendar";
  return "weather";
 }

 static ImageSource WidgetIcon(string kind){
  string key="widget:"+kind;
  ImageSource cached;
  if(iconCache.TryGetValue(key,out cached))return cached;
  var group=new DrawingGroup();
  group.Children.Add(new GeometryDrawing(SB(0x33,0x90,0xF8,0xDC),null,new RectangleGeometry(new Rect(0,0,24,24),7,7)));
  var pen=new Pen(SB(0xFF,0x9C,0xF4,0xDF),1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  Geometry geo;
  if(kind=="clock"){
   var gg=new GeometryGroup();
   gg.Children.Add(new EllipseGeometry(new Point(12,12),6.8,6.8));
   gg.Children.Add(new LineGeometry(new Point(12,8.3),new Point(12,12.2)));
   gg.Children.Add(new LineGeometry(new Point(12,12.2),new Point(15.1,14)));
   geo=gg;
  }else if(kind=="calendar"){
   geo=Geometry.Parse("M6.5 5.5 h11 a2 2 0 0 1 2 2 v10 a2 2 0 0 1 -2 2 h-11 a2 2 0 0 1 -2 -2 v-10 a2 2 0 0 1 2 -2 z M4.5 10 h15 M8.5 3.8 v3.2 M15.5 3.8 v3.2");
  }else{
   geo=Geometry.Parse("M7.2 18.2 h9.6 a3.6 3.6 0 0 0 0.5 -7.17 a5.3 5.3 0 0 0 -10.25 -1.1 a4.15 4.15 0 0 0 0.15 8.27 z");
  }
  group.Children.Add(new GeometryDrawing(null,pen,geo));
  group.Freeze();
  var img=new DrawingImage(group);img.Freeze();
  iconCache[key]=img;return img;
 }

 static ImageSource FallbackIcon(){
  ImageSource cached;
  if(iconCache.TryGetValue("fallback",out cached))return cached;
  var group=new DrawingGroup();
  group.Children.Add(new GeometryDrawing(SB(0x33,0x90,0xF8,0xDC),null,new RectangleGeometry(new Rect(0,0,24,24),7,7)));
  var pen=new Pen(SB(0xFF,0x9C,0xF4,0xDF),1.8){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  group.Children.Add(new GeometryDrawing(null,pen,Geometry.Parse("M12 5.5 L18.5 12 L12 18.5 L5.5 12 Z M12 9.5 v5 M12 12 h0.01")));
  group.Freeze();
  var img=new DrawingImage(group);img.Freeze();
  iconCache["fallback"]=img;return img;
 }

  // ---------- live dock preview ----------
 void RefreshPreview(){
  previewRow.Children.Clear();
  int total=store.Items.Count;
  if(total==0){previewRow.Children.Add(Tx("Панель пуста",12.5,"#6E8CA0",400));return;}
  int shown=Math.Min(total,12);
  double cellW=shown<=8?74:68;
  double gap=shown<=8?20:(shown<=10?12:(total>shown?4:7));
  for(int i=0;i<shown;i++){
   var cell=PreviewCell(store.Items[i],i,cellW);
   if(i>0)cell.Margin=new Thickness(gap,0,0,0);
   previewRow.Children.Add(cell);
  }
  if(total>shown){var more=Tx("+"+(total-shown),13,"#9FBACD",600);more.Margin=new Thickness(12,0,0,0);previewRow.Children.Add(more);}
 }

 FrameworkElement PreviewCell(Entry e,int index,double cellW){
  bool widget=IsWidget(e);
  bool ok=widget||store.Available(e);
  var cell=new StackPanel{Width=cellW,VerticalAlignment=VerticalAlignment.Center,Opacity=ok?1:0.45,Cursor=Cursors.Hand};
  FrameworkElement top;
  string label;
  if(widget){
   string kind=WidgetKind(e.target??"");
   string txt=kind=="clock"?DateTime.Now.ToString("HH:mm",CultureInfo.InvariantCulture):(kind=="calendar"?DateTime.Now.ToString("dd MMM",Ru):"Погода");
   top=new Border{Height=40,CornerRadius=new CornerRadius(12),Background=SB(0x16,0x90,0xF8,0xDC),BorderBrush=SB(0x52,0x90,0xF8,0xDC),BorderThickness=new Thickness(1),Padding=new Thickness(10,0,10,0),HorizontalAlignment=HorizontalAlignment.Center,Child=Tx(txt,kind=="weather"?12.5:14.5,"#9AFAE3",600)};
   label=string.IsNullOrWhiteSpace(e.label)?PanelStore.WidgetName(kind=="clock"?0:(kind=="calendar"?1:2)):e.label;
  }else{
   var icon=new Image{Source=IconFor(e,false),Width=40,Height=40,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
   RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
   top=icon;
   label=DisplayName(e);
  }
  var lbl=Tx(label,11.5,"#F3FAFF",400);lbl.HorizontalAlignment=HorizontalAlignment.Center;lbl.MaxWidth=cellW;lbl.TextAlignment=TextAlignment.Center;lbl.Margin=new Thickness(0,5,0,0);
  cell.Children.Add(top);cell.Children.Add(lbl);
  int idx=index;
  cell.MouseLeftButtonUp+=(s,a)=>{a.Handled=true;if(idx<list.Items.Count){list.SelectedIndex=idx;list.ScrollIntoView(list.Items[idx]);}};
  return cell;
 }

 // ---------- edit sheet ----------
 FrameworkElement FieldBlock(string label,string placeholder,TextBox box){
  var sp=new StackPanel{Margin=new Thickness(0,0,0,14)};
  var l=Tx(label,13.5,"#9FBACD",400);l.Margin=new Thickness(0,0,0,6);sp.Children.Add(l);
  box.Style=inputStyle;box.Height=44;box.VerticalContentAlignment=VerticalAlignment.Center;
  if(!string.IsNullOrEmpty(placeholder)){
   var host=new Grid();
   host.Children.Add(box);
   var ph=Tx(placeholder,14,"#6E8CA0",400);ph.Margin=new Thickness(14,0,14,0);ph.IsHitTestVisible=false;ph.VerticalAlignment=VerticalAlignment.Center;
   host.Children.Add(ph);
   box.TextChanged+=(s,e)=>{ph.Visibility=string.IsNullOrEmpty(box.Text)?Visibility.Visible:Visibility.Collapsed;};
   sp.Children.Add(host);
  }else sp.Children.Add(box);
  return sp;
 }

 static Border MiniButton(string label,Action click){
  var t=Tx(label,13.5,"#E8F5FC",400);t.HorizontalAlignment=HorizontalAlignment.Center;
  var nb=SB(0x17,0xFF,0xFF,0xFF);var hb=SB(0x2A,0xFF,0xFF,0xFF);var nbr=SB(0x24,0xFF,0xFF,0xFF);var hbr=SB(0x66,0x90,0xF8,0xDC);
  var b=new Border{Child=t,Height=34,CornerRadius=new CornerRadius(10),Padding=new Thickness(14,0,14,0),Background=nb,BorderBrush=nbr,BorderThickness=new Thickness(1),Cursor=Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
  b.MouseEnter+=(s,e)=>{b.Background=hb;b.BorderBrush=hbr;};
  b.MouseLeave+=(s,e)=>{b.Background=nb;b.BorderBrush=nbr;};
  b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(click!=null)click();};
  return b;
 }

 void BuildSheet(Grid outer){
  try{inputStyle=(Style)XamlReader.Parse(InputXaml);}catch{}
  editOverlay=new Grid{Margin=new Thickness(-22),Visibility=Visibility.Collapsed};
  editOverlay.Children.Add(new Border{CornerRadius=new CornerRadius(18),Background=SB(0x99,0x03,0x09,0x10)});
  var sheet=new Border{Width=660,CornerRadius=new CornerRadius(18),Background=Grad(Color.FromRgb(0x13,0x29,0x3F),Color.FromRgb(0x0B,0x1B,0x2B),160),BorderBrush=SB(0x91,0x91,0xBD,0xE7),BorderThickness=new Thickness(1.3),Padding=new Thickness(28,24,28,24),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  sheet.Effect=new DropShadowEffect{BlurRadius=42,ShadowDepth=0,Direction=270,Opacity=0.55,Color=Colors.Black};
  var body=new StackPanel();
  var head=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,20)};
  editIconHeader=new Image{Width=56,Height=56,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0)};
  RenderOptions.SetBitmapScalingMode(editIconHeader,BitmapScalingMode.HighQuality);
  var ht=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  ht.Children.Add(Tx("Изменить значок",19,"#F2FBFF",600));
  editSub=Tx("",13.5,"#9FBACD",400);editSub.Margin=new Thickness(0,4,0,0);editSub.MaxWidth=520;ht.Children.Add(editSub);
  head.Children.Add(editIconHeader);head.Children.Add(ht);
  body.Children.Add(head);

  editName=new TextBox();editTarget=new TextBox();editArgs=new TextBox();editWork=new TextBox();
  body.Children.Add(FieldBlock("Название","",editName));
  body.Children.Add(FieldBlock("Программа","",editTarget));
  var two=new Grid{Margin=new Thickness(0,0,0,14)};
  two.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  two.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(14)});
  two.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  var fa=FieldBlock("Аргументы запуска","--profile-directory=\"Profile 1\"",editArgs);fa.Margin=new Thickness(0);Grid.SetColumn(fa,0);
  var fw=FieldBlock("Рабочая папка","по умолчанию — папка пользователя",editWork);fw.Margin=new Thickness(0);Grid.SetColumn(fw,2);
  two.Children.Add(fa);two.Children.Add(fw);body.Children.Add(two);

  var iconLbl=Tx("Иконка",13.5,"#9FBACD",400);iconLbl.Margin=new Thickness(0,0,0,6);body.Children.Add(iconLbl);
  var ir=new Border{Height=54,CornerRadius=new CornerRadius(12),Background=SB(0x0D,0xFF,0xFF,0xFF),BorderBrush=SB(0x21,0xFF,0xFF,0xFF),BorderThickness=new Thickness(1)};
  var ig=new Grid{Margin=new Thickness(12,0,10,0)};
  ig.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  ig.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  ig.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  ig.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  editIconRow=new Image{Width=34,Height=34,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,12,0)};
  RenderOptions.SetBitmapScalingMode(editIconRow,BitmapScalingMode.HighQuality);
  editIconText=Tx("Как у программы",15,"#6E8CA0",400);editIconText.Margin=new Thickness(0,0,10,0);
  Grid.SetColumn(editIconRow,0);ig.Children.Add(editIconRow);
  Grid.SetColumn(editIconText,1);ig.Children.Add(editIconText);
  var pick=MiniButton("Выбрать файл…",PickIcon);pick.Margin=new Thickness(0,0,8,0);Grid.SetColumn(pick,2);ig.Children.Add(pick);
  var resetI=MiniButton("Сбросить",()=>{editIconPath="";UpdateEditPreview();});Grid.SetColumn(resetI,3);ig.Children.Add(resetI);
  ir.Child=ig;body.Children.Add(ir);

  var sb=new Grid{Margin=new Thickness(0,22,0,0)};
  sb.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  sb.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  editHint=Tx("Enter — применить · Esc — отмена",13.5,"#6E8CA0",400);editHint.Margin=new Thickness(0,0,14,0);
  Grid.SetColumn(editHint,0);sb.Children.Add(editHint);
  var btns=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  var cancel=GhostButton("Отмена",CloseEdit);cancel.Height=44;cancel.CornerRadius=new CornerRadius(13);cancel.Padding=new Thickness(24,0,24,0);cancel.Margin=new Thickness(0,0,12,0);
  if(cancel.Child is TextBlock) ((TextBlock)cancel.Child).FontSize=15;
  var ok=AccentButton("Готово",ApplyEdit);ok.Height=44;ok.CornerRadius=new CornerRadius(13);ok.Padding=new Thickness(28,0,28,0);
  if(ok.Child is TextBlock) ((TextBlock)ok.Child).FontSize=15;
  btns.Children.Add(cancel);btns.Children.Add(ok);
  Grid.SetColumn(btns,1);sb.Children.Add(btns);
  body.Children.Add(sb);

  sheet.Child=body;
  editOverlay.Children.Add(sheet);
  outer.Children.Add(editOverlay);

  editTarget.TextChanged+=(s,e)=>{if(editIndex>=0)UpdateEditPreview();};
 }

 string RelPath(string path){
  try{
   string r=Path.GetFullPath(root).TrimEnd('\\')+'\\';
   string p=Path.GetFullPath(path);
   if(p.StartsWith(r,StringComparison.OrdinalIgnoreCase))return p.Substring(r.Length);
  }catch{}
  return path;
 }

 void PickIcon(){
  var dlg=new Microsoft.Win32.OpenFileDialog{Title="Выберите иконку",Filter="Иконки (*.png;*.ico;*.jpg;*.jpeg;*.bmp)|*.png;*.ico;*.jpg;*.jpeg;*.bmp|Все файлы (*.*)|*.*",CheckFileExists=true,Multiselect=false};
  if(dlg.ShowDialog(this)!=true)return;
  editIconPath=RelPath(dlg.FileName);
  UpdateEditPreview();
 }

 void UpdateEditPreview(){
  if(editIndex<0)return;
  var temp=new Entry{label=editName.Text,target=editTarget.Text.Trim(),args=editArgs.Text,workingDirectory=editWork.Text,icon=editIconPath};
  var img=IconFor(temp,false);
  editIconHeader.Source=img;editIconRow.Source=img;
  bool hasIcon=!string.IsNullOrEmpty(editIconPath);
  editIconText.Text=hasIcon?editIconPath:"Как у программы";
  editIconText.Foreground=B(hasIcon?"#E6F3FB":"#6E8CA0");
  editSub.Text=string.IsNullOrWhiteSpace(temp.target)?"Путь не указан":temp.target;
 }

 void OpenEdit(int index){
  if(index<0||index>=store.Items.Count)return;
  var e=store.Items[index];
  if(IsWidget(e))return;
  editIndex=index;
  editIconPath=e.icon??"";
  editName.Text=e.label??"";
  editTarget.Text=e.target??"";
  editArgs.Text=e.args??"";
  editWork.Text=e.workingDirectory??"";
  editHint.Text="Enter — применить · Esc — отмена";editHint.Foreground=B("#6E8CA0");
  UpdateEditPreview();
  editOverlay.Visibility=Visibility.Visible;
  Dispatcher.BeginInvoke(new Action(()=>{editName.Focus();editName.SelectAll();}),DispatcherPriority.Input);
 }

 void CloseEdit(){editIndex=-1;editOverlay.Visibility=Visibility.Collapsed;}

 void ApplyEdit(){
  if(editIndex<0||editIndex>=store.Items.Count){CloseEdit();return;}
  string target=editTarget.Text.Trim();
  if(target.Length==0){editHint.Text="Укажите программу или путь к файлу.";editHint.Foreground=B("#FFB9A6");editTarget.Focus();return;}
  var e=store.Items[editIndex];
  e.label=editName.Text.Trim();
  e.target=target;
  e.args=editArgs.Text.Trim();
  e.workingDirectory=editWork.Text.Trim();
  e.icon=editIconPath;
  int idx=editIndex;
  CloseEdit();
  Refresh(idx);
 }

 // ---------- actions ----------
 void SetStatus(string msg){status.Text=msg??("На панели "+store.Items.Count+" · Удаление с панели сохраняет файлы и программы.");status.Foreground=B("#9FBACD");}
 void SetError(string msg){status.Text=msg;status.Foreground=B("#FFB9A6");}

 void UpdateActions(){
  int i=list.SelectedIndex;int n=store.Items.Count;
  Enable(upBtn,i>0);
  Enable(downBtn,i>=0&&i<n-1);
  Enable(removeBtn,i>=0);
  Enable(editBtn,i>=0&&i<n&&!IsWidget(store.Items[i]));
 }

 void Shift(int delta){
  int i=list.SelectedIndex;if(i<0)return;
  int to=i+delta;if(to<0||to>=store.Items.Count)return;
  store.Move(i,to);Refresh(to);
 }

 void RemoveSelected(){
  int i=list.SelectedIndex;if(i<0)return;
  store.Remove(i);Refresh(Math.Min(i,store.Items.Count-1));
 }

 void InsertPaths(IEnumerable<string> paths){
  int where=list.SelectedIndex>=0?list.SelectedIndex+1:store.Items.Count;
  store.AddPaths(paths,where);
  if(store.Items.Count>0)Refresh(Math.Min(where,store.Items.Count-1));
 }

 void AddApplications(){
  var dlg=new Microsoft.Win32.OpenFileDialog{Title="Добавить приложение на панель",Filter="Программы (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|Все файлы (*.*)|*.*",Multiselect=true,CheckFileExists=true};
  if(dlg.ShowDialog(this)!=true)return;
  InsertPaths(dlg.FileNames);
 }

 void AddShortcut(){
  var dlg=new Microsoft.Win32.OpenFileDialog{Title="Добавить ярлык на панель",Filter="Ярлыки (*.lnk)|*.lnk|Все файлы (*.*)|*.*",Multiselect=true,CheckFileExists=true};
  if(dlg.ShowDialog(this)!=true)return;
  InsertPaths(dlg.FileNames);
 }

 void AddFolder(){
  using(var dlg=new System.Windows.Forms.FolderBrowserDialog()){
   dlg.Description="Выберите папку для панели";
   dlg.ShowNewFolderButton=false;
   var helper=new WindowInteropHelper(this);
   var owner=new DialogOwner{Handle=helper.Handle};
   if(dlg.ShowDialog(owner)!=System.Windows.Forms.DialogResult.OK)return;
   InsertPaths(new[]{dlg.SelectedPath});
  }
 }

 void Save(){
  try{
   store.Save();
   status.Text="Сохранено · панель уже обновлена";status.Foreground=B("#9CF4DF");
   Enable(upBtn,false);Enable(downBtn,false);Enable(removeBtn,false);Enable(editBtn,false);
   var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
   t.Tick+=(s,e)=>{t.Stop();Close();};
   t.Start();
  }catch(Exception ex){SetError(ex.Message);}
 }

 // ---------- menus ----------
 ContextMenu NewMenu(){
  var cm=new ContextMenu{Placement=PlacementMode.Bottom,HorizontalOffset=0,VerticalOffset=4,HasDropShadow=false};
  cm.Template=(ControlTemplate)XamlReader.Parse(MenuXaml);
  cm.ItemContainerStyle=(Style)XamlReader.Parse(MenuItemXaml);
  return cm;
 }

 static MenuItem MenuRow(string text,ImageSource icon,bool present,Action click){
  var sp=new StackPanel{Orientation=Orientation.Horizontal};
  if(icon!=null)sp.Children.Add(new Image{Source=icon,Width=20,Height=20,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)});
  else sp.Children.Add(new Border{Width=20,Height=20,Margin=new Thickness(0,0,10,0)});
  var label=Tx(text,13.5,"#ECF7FC",400);label.Margin=new Thickness(0,0,14,0);sp.Children.Add(label);
  var mark=Tx(present?"✓":"",13,"#90F8DC",600);mark.Width=14;mark.TextAlignment=TextAlignment.Center;sp.Children.Add(mark);
  var mi=new MenuItem{Header=sp,IsEnabled=!present};
  mi.Click+=(s,e)=>{if(click!=null)click();};
  return mi;
 }

 void ShowWidgetsMenu(FrameworkElement owner){
  try{
   var cm=NewMenu();
   for(int i=0;i<3;i++){
    int idx=i;bool has=store.HasWidget(i);
    cm.Items.Add(MenuRow(PanelStore.WidgetName(i),WidgetIcon(WidgetKind(PanelStore.WidgetTarget(i))),has,()=>{store.AddWidget(idx);Refresh(store.Items.Count-1);}));
   }
   cm.PlacementTarget=owner;cm.IsOpen=true;
  }catch(Exception ex){SetError(ex.Message);}
 }

 void ShowDefaultsMenu(FrameworkElement owner){
  try{
   var cm=NewMenu();
   var defs=store.DefaultItems();
   for(int i=0;i<defs.Count;i++){
    int idx=i;bool has=store.HasDefault(i);var e=defs[i];
    string label=string.IsNullOrWhiteSpace(e.label)?Path.GetFileNameWithoutExtension(e.target):e.label;
    cm.Items.Add(MenuRow(label,IconFor(e,false),has,()=>{store.AddDefault(idx);Refresh(store.Items.Count-1);}));
   }
   cm.PlacementTarget=owner;cm.IsOpen=true;
  }catch(Exception ex){SetError(ex.Message);}
 }

 // ---------- drag reorder ----------
 void DragSetup(){
  Point start=new Point();int press=-1;
  list.PreviewMouseLeftButtonDown+=(s,e)=>{
   press=-1;
   if(e.ChangedButton!=MouseButton.Left)return;
   var item=ItemFrom(e.OriginalSource as DependencyObject);
   if(item==null)return;
   int index=list.Items.IndexOf(item);
   if(e.ClickCount==2){e.Handled=true;OpenEdit(index);return;}
   press=index;start=e.GetPosition(list);
  };
  list.PreviewMouseMove+=(s,e)=>{
   if(press<0||e.LeftButton!=MouseButtonState.Pressed)return;
   var p=e.GetPosition(list);
   if(Math.Abs(p.X-start.X)<6&&Math.Abs(p.Y-start.Y)<6)return;
   int from=press;press=-1;
   try{DragDrop.DoDragDrop(list,new DataObject(typeof(int),from),DragDropEffects.Move);}catch{}
  };
  list.DragOver+=(s,e)=>{e.Effects=e.Data.GetDataPresent(typeof(int))?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
  list.Drop+=(s,e)=>{
   e.Handled=true;
   if(!e.Data.GetDataPresent(typeof(int)))return;
   int from=(int)e.Data.GetData(typeof(int));
   int to=DropIndex(e.GetPosition(list));
   if(from>=0&&from<store.Items.Count&&to>=0&&to!=from){store.Move(from,to);Refresh(to);}
  };
 }

 static DependencyObject ItemFrom(DependencyObject d){
  while(d!=null){
   var item=d as ListBoxItem;
   if(item!=null)return item;
   d=VisualTreeHelper.GetParent(d);
  }
  return null;
 }

 int DropIndex(Point p){
  for(int i=0;i<list.Items.Count;i++){
   var c=list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
   if(c==null)continue;
   var origin=c.TranslatePoint(new Point(0,0),list);
   if(p.Y<origin.Y+c.ActualHeight/2)return i;
  }
  return list.Items.Count-1;
 }
}

public static class Program {
 [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [STAThread] public static void Main(string[] args){
  try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch{}
  string config=null;
  for(int i=0;i<args.Length;i++){
   if(args[i]=="--config"&&i+1<args.Length){config=args[i+1];i++;}
   else if(args[i].StartsWith("--config="))config=args[i].Substring(9);
  }
  string root=AppDomain.CurrentDomain.BaseDirectory;
  if(string.IsNullOrWhiteSpace(config))config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PolarSignal","panel.json");
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"Полярный сигнал — Настроить панель",MessageBoxButton.OK,MessageBoxImage.Warning);e.Handled=true;};
  try{app.Run(new EditorWindow(root,config));}
  catch(Exception ex){MessageBox.Show(ex.Message,"Полярный сигнал — Настроить панель",MessageBoxButton.OK,MessageBoxImage.Warning);}
 }
}

}
