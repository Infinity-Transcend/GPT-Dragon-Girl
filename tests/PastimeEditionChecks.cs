using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        internal string PastimeFrameUnderTest { get { return visiblePose; } }
        internal DateTime NextPastimeUnderTest { get { return nextGesture; } }
    }
    internal static partial class Checks
    {
        static void CheckPastimeEdition(string profile)
        {
            string directory=Path.Combine(profile,"pastime-edition");
            try { CheckPastimeContents(directory); }
            finally {
                if(Directory.Exists(directory)) {
                    foreach(var file in Directory.GetFiles(directory))File.Delete(file);
                    Directory.Delete(directory);
                }
            }
        }
        static void CheckPastimeContents(string directory)
        {
            var app=new Companion(directory);
            var images=new HashSet<string>();
            var random=new Random(232);
            Expect(Pastime.All.Length==24 && Pastime.All.Select(x=>x.Title).Distinct().Count()==24,"24 new named illustrated actions per form");
            foreach(bool mature in new[]{false,true}) {
                app.State.MatureForm=mature;
                var pages=mature ? DragonVoice.ElegantPages : DragonVoice.ChibiPages;
                var weather=mature ? DragonVoice.ElegantWeather : DragonVoice.ChibiWeather;
                var greetings=pages.SelectMany(page=>page.Words).Concat(weather.SelectMany(lines=>lines)).ToArray();
                Expect(greetings.Length==144 && greetings.Distinct().Count()==144 && pages.SelectMany(page=>page.Poses).Distinct().All(key=>app.Art(key)!=null),"144 original greetings with available form-appropriate artwork");
                foreach(var action in Pastime.All) {
                    if(DragonVoice.RequestedGesture("请给我"+action.Title)!=action.Key || action.QLine==action.MatureLine)
                        throw new Exception(action.Title+" has no matching request or individual voice");
                    foreach(string key in new[]{action.Key,action.Key+"-end"}) {
                        string resolved=mature ? FormArt.Resolve(key) : key;
                        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("art."+resolved+".png"))
                        using(var sha=SHA256.Create()) {
                            if(stream==null || !images.Add(Convert.ToBase64String(sha.ComputeHash(stream))) || app.Art(key).PixelHeight!=512)
                                throw new Exception("Missing or reused pastime stage "+resolved);
                        }
                    }
                }
            }
            Expect(images.Count==96,"96 distinct transparent PNGs cover both illustrated stages in each form");
            var history=new List<string>();
            string[] catalog=Pastime.All.Select(x=>x.Key).ToArray();
            for(int i=0;i<80;i++) {
                string[] recent=history.Skip(Math.Max(0,history.Count-14)).ToArray();
                if(recent.Contains(Companion.DrawVaried(catalog,history,random,null)))throw new Exception("Random draw repeats too soon");
            }
            Expect(history.Count==24,"Random rotation covers every action before recycling and avoids recent actions");
            for(int i=0;i<100;i++)if(PetState.IdleSeconds(1,random)<120 || PetState.IdleSeconds(2,random)<36 || PetState.IdleSeconds(3,random)>37)
                throw new Exception("Autonomous action interval outside advertised range");
            app.State.RoamFrequency=0;app.State.ActionFrequency=3;app.State.RecentIdleActions.AddRange(history);app.Save();
            var restored=new Companion(directory).State;
            Expect(restored.RoamFrequency==0 && restored.ActionFrequency==3 && restored.RecentIdleActions.SequenceEqual(history),"Autonomous action rate and deck survive restart independently of roaming");
            app.State.ActionFrequency=0;Expect(!app.IdleActionsAllowed,"Autonomous actions disabled");
            app.State.ActionFrequency=2;app.State.Sleeping=true;Expect(!app.IdleActionsAllowed,"Sleeping suppresses spontaneous actions");app.State.Sleeping=false;
            var pet=new PetWindow(app);app.AttachSceneTestPet(pet);
            var house=new StudioWindow(app);
            try {
                pet.Show();
                house.ShowActivated=false;house.Show();house.ShowPage("settings");house.UpdateLayout();
                var root=(FrameworkElement)house.Content;
                var rate=FindChild<ComboBox>(root,c=>AutomationProperties.GetName(c)=="自主动作频率");
                rate.SelectedIndex=1;double slow=(pet.NextPastimeUnderTest-DateTime.UtcNow).TotalSeconds;
                rate.SelectedIndex=3;double quick=(pet.NextPastimeUnderTest-DateTime.UtcNow).TotalSeconds;
                rate.SelectedIndex=0;
                Expect(slow>118 && slow<=180 && quick>16 && quick<=37 && pet.NextPastimeUnderTest==DateTime.MaxValue &&
                    app.State.RoamFrequency==0 && app.State.ProactiveHello,"Changing frequency in settings immediately updates the pet timer without changing roaming or greetings");
                var place=new WeatherPlace {Id="test-cold",Name="山谷",Latitude=35,Report=new WeatherReport {
                    FetchedUtc=DateTime.UtcNow.Ticks,Code=1,Feels=7,Temperature=7,Daylight=true}};
                app.State.WeatherPlaces.Add(place);app.State.WeatherPlaceId=place.Id;
                var cold=new HashSet<string>();
                for(int n=0;n<8;n++) {
                    string posture; string greeting=app.GreetingOnRequest(true,out posture);
                    if(!greeting.Contains("7°C") || !cold.Add(posture))throw new Exception("Cold-weather greeting rotation stopped");
                }
                Expect(cold.Count==8 && app.State.ActionFrequency==0,"Eight consecutive greetings at 7°C show eight different poses with autonomous performance disabled");
                house.ShowPage("gallery");house.UpdateLayout();
                string key=Pastime.All[0].Key;
                var tile=FindChild<Button>(root,b=>AutomationProperties.GetName(b)==Pastime.All[0].Title);
                tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(pet.PastimeFrameUnderTest==key,"Manual gallery request shows preparation even at frequency off");
                PumpUntil(()=>pet.PastimeFrameUnderTest==key+"-end","Two-stage illustrated action finishes on desktop",3500);
                app.PerformGesture(key);
                app.PerformGesture("wave");
                PumpUntil(()=>!string.IsNullOrEmpty(pet.PastimeFrameUnderTest),"Second gesture visible",1000);
                Expect(pet.PastimeFrameUnderTest=="wave","Explicit gestures take priority over previous pastime");
                app.State.ReducedMotion=true; app.PerformGesture(key);
                Expect(pet.PastimeFrameUnderTest==key+"-end","Reduced motion presents the completed illustration");
            } finally {house.Close();app.AttachSceneTestPet(null);pet.Close();}
        }
    }
}
