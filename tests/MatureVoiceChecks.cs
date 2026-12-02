using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckMatureVoice(string parent)
        {
            var folder=Path.Combine(parent,"mature-voice");
            try { RunMatureVoice(folder); }
            finally { CleanMatureProfile(folder); }
        }

        static void CleanMatureProfile(string folder)
        {
            if(!Directory.Exists(folder)) return;
            foreach(string suffix in new[]{"",".bak",".tmp"}) File.Delete(Path.Combine(folder,"companion.xml"+suffix));
            Directory.Delete(folder);
        }

        static void RunMatureVoice(string folder)
        {
            var companion=new Companion(folder);
            var state=companion.State;
            var voice=new DragonVoice(new Random(149),state.RecentWeatherGestures,state);
            state.MatureForm=true;
            Expect(DragonVoice.PersonaFor(true).Contains("温婉端庄") &&
                Companion.ComposePetMessage("还记得我吗？",false,"","青岚",true).Contains("成熟形态") &&
                Companion.UserFacingText(Companion.ComposePetMessage("还记得我吗？",false,"","青岚",true))=="还记得我吗？" &&
                Companion.ComposePetMessage("聊聊",false).Contains("Q版"),"Both chat wire personas follow a transformation in an existing thread without altering the user's text");
            Expect(companion.Reply("你叫什么名字").Contains(state.CharacterName) &&
                companion.Reply("你叫什么名字").Contains("长裙"),"Offline mature introduction keeps the companion's chosen name");
            foreach(string gesture in DragonVoice.GestureKeys) {
                string line=companion.PerformGesture(gesture);
                if(string.IsNullOrWhiteSpace(line) || DragonVoice.LinesFor(gesture).Contains(line))
                    throw new InvalidOperationException("Missing mature gesture writing: "+gesture);
            }
            Expect(true,"Every daily and seasonal gesture uses individually authored mature dialogue");
            var cold=new WeatherPlace{Name="测试城",Latitude=35,Report=new WeatherReport{Code=2,Feels=7,Temperature=7,Daylight=true}};
            var seen=new HashSet<string>();
            var poses=new HashSet<string>();
            for(int i=0;i<7;i++){
                string pose;
                string line=voice.DeskGreeting(state,cold,true,new DateTime(2026,12,2,9,0,0),true,out pose);
                seen.Add(line);poses.Add(pose);
                if(!line.Contains("测试城") || !line.Contains("7°C"))throw new InvalidOperationException("Weather context lost");
            }
            Expect(seen.Count==7 && poses.Count>=6,"Mature 7-degree greetings keep the selected city, temperature and a rotating set of cold-weather actions");
            var titles=new HashSet<string>();var beats=new HashSet<string>();
            foreach(var old in ActionScene.All) {
                var grown=ActionScene.Find(old.Key,true);
                if(grown==null || grown.Title==old.Title || grown.Beats.Length!=3 || !titles.Add(grown.Title) ||
                    ActionScene.Requested(grown.Title,state.CharacterName,true)!=grown ||
                    ActionScene.Requested(old.Requests[0],state.CharacterName,true)!=grown)throw new InvalidOperationException("Mature show alias missing: "+old.Key);
                for(int i=0;i<3;i++) if(grown.Beats[i].Line==old.Beats[i].Line || !beats.Add(grown.Beats[i].Line))
                    throw new InvalidOperationException("Duplicate mature stage");
            }
            Expect(titles.Count==16 && beats.Count==48,"Sixteen rewritten three-act stories retain original shortcuts and have 48 unique beats");
            var show=ActionScene.Find("ribbon",true);
            companion.PlayScene(show);companion.AdvanceScene();
            state.MatureForm=false;companion.RefreshSceneForm();
            Expect(companion.CurrentScene==ActionScene.Find("ribbon") && companion.SceneStage==1 && companion.SceneTimerStarted,
                "Switching form mid-show translates the current beat and keeps its live timer");
            companion.InterruptScene();
            state.MatureForm=true;
            Expect(DragonVoice.TouchAreaAt(.5,.15)==TouchArea.Crown && DragonVoice.TouchAreaAt(.1,.45)==TouchArea.Wing &&
                DragonVoice.TouchAreaAt(.49,.5)==TouchArea.Sleeve && DragonVoice.TouchAreaAt(.49,.9)==TouchArea.Hem,
                "Mature touch distinguishes crown, wing edge, sleeves and hem");
            foreach(TouchArea area in Enum.GetValues(typeof(TouchArea)))for(int stage=0;stage<3;stage++){
                string pose=voice.TouchPose(stage,area);
                if(!pose.StartsWith("pat-") || voice.TouchWords(pose,state)==voice.TouchWords(pose,state))
                    throw new InvalidOperationException("Mature touch did not rotate: "+area+" "+pose);
            }
            Expect(true,"Touch area and tap rhythm choose varied mature replies for the main pet and echoes");
            state.MatureForm=false;
            Expect(companion.PerformGesture("tea")!=null && companion.Reply("你叫什么名字").Contains("小白龙"),
                "Switching back restores the original offline persona");
        }
    }
}
