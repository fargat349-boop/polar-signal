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

 sealed class City {public string CityName{get;set;} public double Lat{get;set;} public double Lon{get;set;}}
 static DateTime nextFeed=DateTime.MinValue;static bool getting;
 static string cityName;
 static readonly HttpClient net=new(){Timeout=TimeSpan.FromSeconds(15)};
 static string Symbol(int w)=>w switch{0=>"clear",1 or 2=>"part",3=>"cloud",45 or 48=>"fog",>=51 and <=57=>"drizzle",>=71 and <=77 or 85 or 86=>"snow",>=95=>"storm",_=>"rain"};
 static async Task Fetch(bool force=false){
 if(getting||(!force&&DateTime.UtcNow<nextFeed))return;
 getting=true;nextFeed=DateTime.UtcNow.AddMinutes(10);
 try{
 var city=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Defaults","city.json"))).RootElement;
 string lat=city.GetProperty("Lat").GetDouble().ToString("F2",CultureInfo.InvariantCulture),lon=city.GetProperty("Lon").GetDouble().ToString("F2",CultureInfo.InvariantCulture);
 var url="https://api.open-meteo.com/v1/forecast?latitude="+lat+"&longitude="+lon+"&current=temperature_2m,weather_code&temperature_unit=celsius&forecast_days=1";
 using var body=JsonDocument.Parse(await net.GetStringAsync(url));
 if(body.RootElement.GetProperty("current_units").GetProperty("temperature_2m").GetString()!="°C"||body.RootElement.GetProperty("utc_offset_seconds").GetInt32()!=0)throw new InvalidDataException();var value=body.RootElement.GetProperty("current");double t=value.GetProperty("temperature_2m").GetDouble();
 if(!double.IsFinite(t)||t< -95||t>70)throw new InvalidDataException();
 var code=value.GetProperty("weather_code").GetInt32();
 Atomic(feed,JsonSerializer.Serialize(new{City=cityName,Point=lat+","+lon,Unit="°C",Observed=value.GetProperty("time").GetString()+"Z",Temp=t,Symbol=Symbol(code),Fetched=DateTime.UtcNow},json));
 ReadWeather();nextFeed=DateTime.UtcNow.AddMinutes(20);Log("Погода обновлена");
 }catch(Exception e){Log("Офлайн: "+e.GetType().Name);try{if(File.Exists(feed))ReadWeather();}catch{condition="Нет данных";temperature="";lastC=null;}if(force&&!testing)Notify("Погода","Нет ответа. Показываю сохранённые данные.");}
 finally{getting=false;}
 }
}