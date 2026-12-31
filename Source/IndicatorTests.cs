using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

partial class Polar {
 // Invoked only by the isolated --test run.
 static void IndicatorTest(){
  var states=new Dictionary<string,Mark>();
  var hw=new HwndSourceParameters("PolarMinimizedTest"){
   Width=300,Height=180,WindowStyle=unchecked((int)0xA0000000),ExtendedWindowStyle=0};
  using(var own=new HwndSource(hw)){
   Assert(!IsWindowVisible(own.Handle)&&IsIconic(own.Handle)&&Shape(own.Handle,false),"owned minimized window");
   var modalParams=new HwndSourceParameters("PolarOwnedTest"){
    Width=200,Height=100,WindowStyle=unchecked((int)0x80000000),ParentWindow=own.Handle};
   using var modal=new HwndSource(modalParams);
   Assert(!IsWindowVisible(modal.Handle)&&FocusOwner(modal.Handle)==own.Handle,"modal focus");
   MergeMark(states,"std:10",true,IsIconic(own.Handle));
   Assert(states["std:10"]==Mark.Open,"minimized is open");
  }
  MergeMark(states,"std:10",true,false);MergeMark(states,"std:10",false,true);
  Assert(states["std:10"]==Mark.Active&&!states.ContainsKey("std:5"),"active wins");
  var empty=new WindowSample();
  CollectMarks(empty,null,IntPtr.Zero,Environment.TickCount64,states);
  Assert(states.Count==0,"all closed");
  var folders=new[]{@"::{test}",@"X:\Pictures",@"X:\Downloads"};
  Assert(FolderId(folders,folders[0],"Этот ПК","Этот ПК")==0&&
   FolderId(folders,folders[1],"Изображения","Изображения - Проводник")==8&&
   FolderId(folders,@"x:\downloads","Загрузки","Загрузки")==9&&
   FolderId(folders,folders[2],"Загрузки","Загрузки 2")==-1&&
   FolderId(folders,folders[1],"Изображения","Загрузки")==-1&&
   FolderId(folders,"","Загрузки","Загрузки")==-1,"Explorer tabs");
  Assert(Match(5,@"C:\Program Files\WindowsApps\OpenAI.Codex_1_x64__2p2nqsd0c76g0\app\ChatGPT.exe","Chrome_WidgetWin_1","Codex")&&
   !Match(5,@"C:\Program Files\WindowsApps\OpenAI.Codex_1_x64__2p2nqsd0c76g0\app\codex.exe","Chrome_WidgetWin_1","Codex")&&
   Match(10,"","TaskManagerWindow","Диспетчер задач"),"eligible apps");

  var scene=Shrink(Dock(),.75);
  Assert(indicators.Select(i=>i.Key).SequenceEqual(Enumerable.Range(0,12).Select(n=>"std:"+n)),"all 12 indicators");
  foreach(var mark in indicators)mark.Set(mark.Key=="std:5"?Mark.Active:mark.Key is "std:1" or "std:2" or "std:4" or "std:9"?Mark.Open:Mark.Closed);
  Verify(scene,"Indicators");
  foreach(var mark in indicators)mark.Set(mark.Key=="std:10"?Mark.Active:Mark.Open);
  Verify(scene,"TaskManagerActive");
  foreach(var mark in indicators)mark.Set(mark.Key=="std:10"?Mark.Open:Mark.Closed);
  Verify(scene,"TaskManagerMinimized");
  foreach(Mark state in Enum.GetValues<Mark>()){
   foreach(var lamp in indicators)lamp.Set(state);
   scene.UpdateLayout();
   for(int j=0;j<12;j++)foreach(double dx in new double[]{-47,0,47})foreach(double y in new double[]{112,160,208,216}){
    var p=new Point((194+112*j+22*(j/4)+dx)*.75,y*.75);
    var tag=(VisualTreeHelper.HitTest(scene,p)?.VisualHit as Border)?.Tag;
    // At this height the outer two points fall outside the original rounded button.
    if(y==216&&dx!=0)Assert(tag==null,"rounded corner");
    else Assert(tag is int v&&v==j,"indicator hit");
   }
  }
  var old=layout;
  try{
   layout=new Layout();Dock();Assert(indicators.Count==0,"no items");
   layout.items.Add(new Entry{id="test",target="widget:clock",label="Часы"});
   layout.items.Add(new Entry{id="custom",target="unregistered:test",label="Другая"});
   layout.items.AddRange(defaults.items.AsEnumerable().Reverse());
   Dock();Assert(indicators.Count==10&&indicators[0].Key=="std:11"&&indicators[9].Key=="std:2","reordered");
   page=1;Dock();Assert(indicators.Count==2&&indicators[0].Key=="std:1"&&indicators[1].Key=="std:0","second page");
  }finally{layout=old;page=0;Dock();}
  var note=Path.Combine(Environment.SystemDirectory,"notepad.exe");string noteKey="exe:"+Path.GetFullPath(note).ToLowerInvariant();
  Assert(ResolveExe(note)==Path.GetFullPath(note)&&KeyFor(new Entry{target=note,label="notepad"})==noteKey,"custom exe key");
  Assert(KeyFor(new Entry{target=@"C:\Windows\explorer.exe",args="shell:Downloads"})=="std:9"&&KeyFor(new Entry{target=@"C:\Windows\explorer.exe",args="shell:Fonts"})==null,"explorer excluded");
  try{
   layout=new Layout();layout.items.Add(new Entry{id="note",target=note,label="Блокнот"});
   Dock();Assert(indicators.Count==1&&indicators[0].Key==noteKey,"custom indicator");
   MergeMark(states,noteKey,true,false);indicators[0].Set(states[noteKey]);Assert(indicators[0].State==Mark.Active,"custom active");
   states.Clear();CollectMarks(empty,null,IntPtr.Zero,Environment.TickCount64,states);indicators[0].Set(states.TryGetValue(noteKey,out var closed)?closed:Mark.Closed);Assert(indicators[0].State==Mark.Closed,"custom closed");
  }finally{layout=old;page=0;Dock();}
  Log("Индикаторы: свёрнутое тестовое окно, фокус, вкладки, страницы, 432 точки, своя программа — OK");

  var liveScene=Shrink(Dock(),.75);
  IndicatorTick();
  var limit=Environment.TickCount64+5000;
  while(currentSample==null&&Environment.TickCount64<limit){Thread.Sleep(30);IndicatorTick();}
  Assert(currentSample!=null&&indicatorReady,"background scan");
  if(currentSample.Explorer.Count>0){
   while(Volatile.Read(ref folderSample)==null&&Environment.TickCount64<limit){Thread.Sleep(30);IndicatorTick();}
  }
  IndicatorTick();
  var actual=currentSample;
  var explorer=Volatile.Read(ref folderSample);
  foreach(var item in indicators)states[item.Key]=item.State;
  Verify(liveScene,"LiveIndicators");
  var stale=new WindowSample{Stamp=Environment.TickCount64-5000};
  foreach(var entry in actual.Apps)stale.Apps.Add(entry.Key,entry.Value);
  var expired=new Dictionary<string,Mark>();
  CollectMarks(stale,explorer,GetForegroundWindow(),Environment.TickCount64,expired);
  Assert(expired.Count==0,"stale");
  int matched=0,checkedMinimized=0;
  for(int id=0;id<12;id++){
   string key="std:"+id;var handle=Existing(key);
   if((handle!=IntPtr.Zero)==(states[key]!=Mark.Closed))matched++;
   if(handle!=IntPtr.Zero&&IsIconic(handle)&&
      (actual.Apps.ContainsKey(handle)||explorer?.Apps.ContainsKey(handle)==true)){
    Assert(states[key]==Mark.Open||states[key]==Mark.Active&&Existing(key,GetForegroundWindow())!=handle,"live minimized");
    checkedMinimized++;
   }
  }
  Log("Чтение окон: совпадений "+matched+"/12, свёрнутых "+checkedMinimized+", с отметкой "+states.Count(m=>m.Value!=Mark.Closed));
 }
}
