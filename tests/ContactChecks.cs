using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        internal static void CheckTouches(string profile)
        {
            var run=new TapRun();
            Expect(run.Release()==0 && run.Finish()==1,"Exactly one release is a head pat");
            run.Release();run.Release();Expect(run.Finish()==2,"Exactly two releases open home without awarding pats");
            run.Release();run.Release();
            Expect(run.Release()==3 && run.Release()==1 && run.Finish()==0,"Three rapid releases become a pat series and the fourth continues it");
            var rhythm=new TouchRhythm();
            Expect(rhythm.Register(0,1)&&rhythm.Stage==0&&rhythm.Speak,"Gentle first touch speaks");
            Expect(rhythm.Register(1.2,1)&&rhythm.Stage==1,"A return touch shows the bashful stage");
            Expect(!rhythm.Register(1.36,1)&&!rhythm.Speak,"Frequent input cannot flood animation or bubbles");
            Expect(rhythm.Register(1.5,1)&&rhythm.Stage==2,"Fast four-touch sequence shows a ticklish response");
            Expect(rhythm.Register(16,1)&&rhythm.Stage==0,"Contact cools down after a break");
            rhythm.Reset();
            for(int i=0;i<7;i++)rhythm.Register(i*1.55,1);
            Expect(rhythm.Stage==2,"Repeated slower pats also build a reaction over the short history");
            var dir=Path.Combine(profile,"contact");
            var app=new Companion(dir);var pet=new PetWindow(app);
            app.AttachSceneTestPet(pet);
            try{
                var voice=new DragonVoice(new Random(402));
                var images=new HashSet<string>();
                for(int tier=0;tier<3;tier++){
                    var keys=new HashSet<string>();
                    for(int step=0;step<3;step++){
                        string pose=voice.TouchPose(tier);keys.Add(pose);
                        if(!images.Add(Digest(Pixels(app.Art(pose)))))throw new Exception("Repeated petting artwork");
                        if(voice.TouchWords(pose,app.State).Length<5)throw new Exception("Missing response");
                    }
                    Expect(keys.Count==3,"Three distinct illustrated poses in contact tier "+tier);
                }
                foreach(var name in new[]{"drag-balance","drag-brace","drag-land"})
                    if(!images.Add(Digest(Pixels(app.Art(name)))))throw new Exception("Repeated drag artwork");
                app.State.ReducedMotion=true;app.State.Quiet=true;
                int before=app.State.Bond;app.Act("pet");
                Expect(app.TouchPreview!=null && app.TouchPreview.StartsWith("pat-") && app.State.Bond==before+1 &&
                    FindChild<Image>((DependencyObject)pet.Content,i=>i.Source==app.Art(app.TouchPreview))!=null,
                    "Normal home and pet action produces original still artwork in quiet reduced-motion mode");
                app.StartFocus(25);long deadline=app.State.FocusEndUtc;app.Act("pet");
                Expect(app.State.FocusEndUtc==deadline && app.TouchPreview==null,"Pat respects active focus");
                app.StopFocus();app.Act("sleep");app.Act("pet");Expect(!app.State.Sleeping,"Pat wakes the sleeping pet");
            }finally{
                app.AttachSceneTestPet(null);pet.Close();
                if(Directory.Exists(dir)){foreach(var file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
            }
        }
    }
}
