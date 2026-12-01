using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void ContextGestures(StudioWindow studio,Companion app,string previews)
        {
            var state=new PetState();
            var voice=new DragonVoice(new Random(32),state.RecentWeatherGestures);
            var city=new WeatherPlace {Id="cold",Name="银杏小站",Latitude=37,
                Report=new WeatherReport {Code=1,Feels=7,Temperature=7,Daylight=true,LocalTime="2026-12-01T09:00",FetchedUtc=DateTime.UtcNow.Ticks}};
            DateTime day=new DateTime(2026,12,1,9,0,0);
            var cold=new HashSet<string>();
            for(int i=0;i<8;i++) {
                string pose; string line=voice.DeskGreeting(state,city,true,day,true,out pose);
                if(!cold.Add(pose) || !line.Contains("7°C") || !DragonVoice.LinesFor(pose).Any(w=>line.EndsWith(w)))
                    throw new Exception("Cold action repeated or caption and posture disagree: "+pose);
            }
            Expect(cold.SetEquals(new[]{"pocketheat","breathhands","earmuffs","waterbottle","knitmitts","chestnuts","scarf","tea"}),
                "Eight successive greetings at 7°C rotate through eight distinct matching actions");
            string previous=state.RecentWeatherGestures.Last();
            state.Normalize();
            voice=new DragonVoice(new Random(32),state.RecentWeatherGestures);
            Expect(voice.WeatherGesture(city.Report)!=previous,"Remembered weather gestures avoid yesterday's last pose after restart");
            var climates=new[]{new WeatherReport{Code=61,Feels=18},new WeatherReport{Code=73,Feels=-3},new WeatherReport{Code=96,Feels=18},
                new WeatherReport{Code=45,Feels=15},new WeatherReport{Code=1,Feels=32},new WeatherReport{Code=2,Feels=16,Daylight=true},
                new WeatherReport{Code=0,Feels=16,Daylight=true},new WeatherReport{Code=0,Feels=16,Daylight=false}};
            var all=new HashSet<string>();
            foreach(var report in climates){
                var options=new HashSet<string>();
                for(int n=0;n<4;n++){var k=voice.WeatherGesture(report); options.Add(k);all.Add(k); if(app.Art(k)==null || string.IsNullOrEmpty(voice.WeatherActionLine(report,k)))throw new Exception("Missing weather action");}
                if(options.Count<4)throw new Exception("Repetitive weather poses");
                for(int n=0;n<10;n++) {
                    var key=voice.WeatherGesture(report);
                    all.Add(key);
                    string caption=voice.WeatherActionLine(report,key);
                    if(!DragonVoice.LinesFor(key).Any(w=>caption.EndsWith(w)))
                        throw new Exception("Wrong prop in weather dialogue: "+key);
                }
            }
            Expect(true,"Every weather group ends with dialogue from the pose actually shown, including legacy props");
            foreach(int season in new[]{0,1,2,3})for(int i=0;i<8;i++)all.Add(voice.SeasonGesture(season));
            all.UnionWith(cold);
            Expect(DailyAction.All.Length==21 && DailyAction.All.All(a=>all.Contains(a.Key)),
                "All 21 new illustrations can be reached through real weather or seasonal greeting pools");
            studio.ShowPage("gallery");var root=(FrameworkElement)studio.Content;
            for(int i=0;i<DailyAction.Shelves.Length;i++) {
                var shelf=DailyAction.Shelves[i];
                FindChild<Button>(root,b=>Equals(b.Content,shelf.Name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                foreach(var action in shelf.Actions) {
                    var btn=FindChild<Button>(root,b=>AutomationProperties.GetName(b)==action.Title);
                    btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(FindChild<Image>(root,img=>AutomationProperties.GetName(img)=="图鉴动作预览" && img.Source==app.Art(action.Key))==null ||
                       !action.Aliases.All(alias=>DragonVoice.RequestedGesture(alias)==action.Key))throw new Exception("Missing gallery action or alias: "+action.Title);
                }
            }
            Expect(true,"All four weather shelves show the actual pose when each of their 21 buttons is pressed");
        }
    }
}
