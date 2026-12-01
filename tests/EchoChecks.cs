using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal PetWindow EchoUnderTest(int id){return echoes[id];}
        internal string DuetResponseUnderTest {get{return meeting==null?null:meeting.RightWords;}}
    }
    internal sealed partial class PetWindow
    {
        internal string DuetCaptionUnderTest {get{return balloon.Visibility==Visibility.Visible?caption.Text:null;}}
        internal void MoveEchoUnderTest(int x,int y){PlaceWindow(x,y,false);FinishDragFeedback();}
        internal string DisplayedEchoPose {get{return visiblePose;}}
        internal void DragEchoTo(Rect target)
        {
            GetWindowRect(hwnd,out pressedWindow);
            pressedAt=new NativePoint{X=pressedWindow.Left+pressedWindow.Width/2,Y=pressedWindow.Top+pressedWindow.Height*2/3};
            pressed=true;dragged=false;Touch();
            MoveHeldPointer(new NativePoint{X=pressedAt.X+(int)target.X-pressedWindow.Left,Y=pressedAt.Y+(int)target.Y-pressedWindow.Top});
            pressed=false;FinishDragPlacement();
        }
        internal static bool VerifyScaledDrag(bool clamp)
        {
            var initial=new NativeRect{Left=-500,Top=300,Right=-252,Bottom=616};
            var grabbed=new NativePoint{X=-438,Y=537}; // 25% across, 75% down
            var area=new NativeRect{Left=0,Top=-40,Right=1920,Bottom=1020};
            var resized=new NativeRect{Left=1100,Top=600,Right=1596,Bottom=1232}; // 100% -> 200%
            var mouse=clamp?new NativePoint{X=1919,Y=1019}:new NativePoint{X=800,Y=560};
            var placed=DragPlacement(initial,grabbed,mouse,resized,area);
            return clamp ? placed.Right==area.Right && placed.Bottom==area.Bottom :
                placed.Left+124==mouse.X && placed.Top+474==mouse.Y;
        }
    }
    internal static partial class Checks
    {
        internal static void CheckEchoes(string profile)
        {
            var a=new Rect(-700,40,248,316);
            var near=new Rect(-569,48,248,316);
            var away=new Rect(-465,48,248,316);
            var zone=new EchoContact();
            Expect(!zone.Observe(a,new Rect(-700,250,248,316),0,true),"Speech bubble overlaps do not count as touching characters");
            Expect(!zone.Observe(a,near,1,false) && zone.Observe(a,near,2,true),"A held drag can release into a real encounter on a negative-coordinate monitor");
            Expect(!zone.Observe(a,near,60,true),"Two companions parked together do not repeat their greeting");
            zone.Observe(a,away,61,true);zone.Observe(a,away,62,true);
            Expect(zone.Observe(a,near,63,true),"Leaving and returning rearms a pair");
            zone.Observe(a,away,64,true);zone.Observe(a,away,65,true);
            Expect(!zone.Observe(a,near,66,true),"Quick repeat collisions respect pair cooldown");
            var doubled=new Rect(near.X*2,near.Y*2,near.Width*2,near.Height*2);
            var big=new Rect(a.X*2,a.Y*2,a.Width*2,a.Height*2);
            Expect(Math.Abs(EchoContact.BodyDistance(a,near)-EchoContact.BodyDistance(big,doubled))<.00001,"Body contact threshold scales with physical DPI");
            Expect(PetWindow.VerifyScaledDrag(false),"Dragging from 100% to 200% preserves the exact fractional grab point");
            Expect(PetWindow.VerifyScaledDrag(true),"100% to 200% drag clamps the resized window to both target work-area edges");
            var deck=new EchoDeck();var random=new Random(12);EchoDuet last=null;
            for(int round=0;round<3;round++){
                var seen=new HashSet<EchoDuet>();
                for(int n=0;n<EchoDuet.All.Length;n++){
                    var next=deck.Draw(random,EchoDeck.Affinity(n%3,(n%3)+1));
                    if(next==last || !seen.Add(next))throw new InvalidOperationException("Duet repeated before the deck finished");
                    last=next;
                }
            }
            Expect(EchoDuet.All.Length==6,"Six paired scenes rotate without back-to-back repeats");
            CheckEchoPair(profile);
            var dir=Path.Combine(profile,"echoes");
            var app=new Companion(dir);
            app.State.Roam=false;app.State.ReducedMotion=true;
            app.State.ProactiveHello=false;app.State.Scale=.62;app.State.AlwaysOnTop=false;
            var primary=new PetWindow(app);app.AttachSceneTestPet(primary);
            try{
                primary.Show();app.RestoreEchoes();
                Expect(app.AddEcho(3) && app.AddEcho() && app.AddEcho() &&
                    !app.AddEcho() && !app.AddEcho(0) && !app.AddEcho(3) && app.EchoIds.SequenceEqual(new[]{1,2,3}),
                    "A specific echo or first available seat can be summoned, up to three independent windows");
                primary.Hide();
                Expect(app.EchoIds.All(id=>!app.EchoUnderTest(id).IsVisible),"Tray hiding hides all echo windows");
                primary.Show();
                Expect(app.EchoIds.All(id=>app.EchoUnderTest(id).IsVisible),"Showing the original restores its visible companions");
                app.RemoveEcho(2);app.RemoveEcho(3);
                var guest=app.EchoUnderTest(1);
                Rect bounds;
                if(!primary.TryBounds(out bounds))throw new InvalidOperationException("No primary native window");
                guest.MoveEchoUnderTest((int)bounds.Left,(int)bounds.Top);
                PumpUntil(()=>app.EchoEncounterActive,"Two overlapping WPF companion windows",3500);
                var call=primary.DuetCaptionUnderTest ?? guest.DuetCaptionUnderTest;
                Expect(EchoDuet.All.Any(d=>d.LeftWords==call &&
                  ((primary.DisplayedEchoPose==d.LeftPose && guest.DisplayedEchoPose==d.RightPose) ||
                   (primary.DisplayedEchoPose==d.RightPose && guest.DisplayedEchoPose==d.LeftPose))),
                  "A native-window collision shows both illustrated roles and its opening line");
                string answer=app.DuetResponseUnderTest;
                PumpUntil(()=>primary.DuetCaptionUnderTest==answer || guest.DuetCaptionUnderTest==answer,"Second companion answers",4500);
                Expect((primary.DuetCaptionUnderTest==null)!=(guest.DuetCaptionUnderTest==null),"The partner answers after the first bubble clears");
                app.State.Quiet=true;app.ApplyEchoSettings();
                Expect(guest.DuetCaptionUnderTest==null,"Quiet settings take effect immediately on a summoned window");
                app.State.Sleeping=true;app.UpdateEchoPoses();
                Expect(!app.EchoEncounterActive && guest.DisplayedEchoPose=="sleep","Sleep interrupts the duet and settles the echo");
                app.State.Sleeping=false;app.UpdateEchoPoses();
                app.RecallEchoes();app.CloseEchoes();app.Save();
                var loaded=new Companion(dir);
                Expect(loaded.EchoIds.SequenceEqual(new[]{1}) && loaded.State.EchoSeats[0].Placed,
                    "Restart preserves only the remaining echo and its own desktop position");
            }finally{
                app.CloseEchoes();app.AttachSceneTestPet(null);primary.Close();
                if(Directory.Exists(dir)){foreach(var file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
            }
        }
        static void CheckEchoPair(string profile)
        {
            var dir=Path.Combine(profile,"echo-pair");
            var companion=new Companion(dir);
            companion.State.Roam=false;companion.State.ProactiveHello=false;
            companion.State.Scale=.57;companion.State.AlwaysOnTop=false;
            var pet=new PetWindow(companion);companion.AttachSceneTestPet(pet);
            try{
                pet.Show();companion.RestoreEchoes();companion.AddEcho(1);companion.AddEcho(2);
                var a=companion.EchoUnderTest(1);var b=companion.EchoUnderTest(2);
                var work=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                pet.MoveEchoUnderTest(work.Right-180,work.Bottom-220);
                a.MoveEchoUnderTest(work.Left+30,work.Top+30);
                b.MoveEchoUnderTest(work.Left+255,work.Top+30);
                Rect first,original;
                if(!a.TryBounds(out first) || !pet.TryBounds(out original))throw new Exception("Missing echo window");
                b.DragEchoTo(first);
                PumpUntil(()=>companion.EchoEncounterActive,"A released echo meets a second echo",3500);
                string answer=companion.DuetResponseUnderTest;
                PumpUntil(()=>a.DuetCaptionUnderTest==answer || b.DuetCaptionUnderTest==answer,"Echo answers echo",4500);
                Rect l,r,unmoved;
                Expect(a.TryBounds(out l) && b.TryBounds(out r) && Math.Abs(l.X-r.X)>40 && pet.TryBounds(out unmoved) &&
                    unmoved==original && pet.DisplayedEchoPose=="idle" && a.DisplayedEchoPose!="idle" && b.DisplayedEchoPose!="idle",
                    "Two echoes dragged together answer one another and keep the original pet in place");
                companion.RemoveEcho(1);
                b.WalkNow(Stroll.Plain);
                Expect(!b.AcceptsDuet && !b.CanOfferHello,"An explicitly requested walk owns the prewarm and walking phases");
                b.FlyNow(FlightStyle.Bank);
                Expect(b.Flying && !b.AcceptsDuet && !pet.Flying,"A manually flying echo stays independent and cannot be interrupted by an encounter");
            }finally{
                companion.CloseEchoes();companion.AttachSceneTestPet(null);pet.Close();
                if(Directory.Exists(dir)){foreach(var file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
            }
        }
    }
}
