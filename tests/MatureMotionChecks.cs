using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        internal BitmapSource RestPlateUnderTest { get { return current.Source as BitmapSource; } }
        internal BitmapSource StepPlateUnderTest { get { return walkingSprite.Source as BitmapSource; } }
        internal string[] WalkingMenuLabels()
        {
            var menu=new ContextMenu();AddMatureWalkMenu(menu);
            var branch=menu.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,"左右漫步"));
            return branch.Items.OfType<MenuItem>().Select(item=>(string)item.Header).ToArray();
        }
    }

    internal static partial class Checks
    {
        static string RenderedFlight(FlightSprite sprite,double time,FlightStyle style,bool right)
        {
            sprite.Measure(new Size(238,256));sprite.Arrange(new Rect(0,0,238,256));
            sprite.Frame(time,6,right,style);
            sprite.UpdateLayout();
            var output=new RenderTargetBitmap(238,256,96,96,PixelFormats.Pbgra32);
            output.Render(sprite);
            return Digest(Pixels(output));
        }

        static void CheckMatureMotion(string profile)
        {
            var choices=new HashSet<Vector>();
            var area=new Rect(-720,-160,1150,760);
            var center=new Point(area.Left+area.Width*.5,area.Top+area.Height*.5);
            var seed=new Random(1507);
            for(int i=0;i<300;i++){
                var route=MatureWalkRoute.Plan(area,center,29,seed);
                if(!area.Contains(route.Finish) || route.Finish.Y!=center.Y || route.Cycles<.5)throw new InvalidOperationException("A walking route escaped the monitor or changed depth");
                choices.Add(route.Heading);
            }
            var west=new Vector(-1,0); var east=new Vector(1,0);
            Expect(choices.SetEquals(new[]{west,east}),"Mature automatic strolling uses both horizontal directions only");
            Expect(MatureWalkRoute.Plan(area,area.TopLeft,29,seed,west)==null &&
                MatureWalkRoute.Plan(area,area.BottomRight,29,seed,east)==null &&
                MatureWalkRoute.Plan(area,area.TopLeft,29,seed).Heading==east &&
                MatureWalkRoute.Plan(area,area.BottomRight,29,seed).Heading==west &&
                MatureWalkRoute.Plan(new Rect(0,0,10,400),new Point(5,200),29,seed)==null,
                "At both monitor edges an automatic walk turns inward; too little horizontal space suppresses the walk");
            foreach(var old in new[]{new Vector(0,1),new Vector(0,-1),new Vector(1,1),new Vector(-1,-1)}) {
                var route=MatureWalkRoute.Plan(area,center,29,seed,old);
                Expect(route.Finish.Y==center.Y && choices.Contains(route.Heading) && (old.X==0 || old.X==route.Heading.X),
                    "Previous depth and diagonal requests now travel horizontally / "+old);
            }
            string folder=Path.Combine(profile,"mature-motion");
            var app=new Companion(folder);
            app.State.Roam=false;app.State.Quiet=true;app.State.AlwaysOnTop=false;app.State.Scale=.65;
            var sprite=new FlightSprite(app);
            string chibi=RenderedFlight(sprite,2,FlightStyle.Cruise,true);
            app.State.MatureForm=true;
            var plates=new HashSet<string>();
            double[] previousPeriods={1.94,2.08,2.20,1.75};
            foreach(var style in Stroll.All) {
                double speedRatio=previousPeriods[Array.IndexOf(Stroll.All,style)]/MatureGait.PeriodFor(style);
                Expect(speedRatio>1.10 && speedRatio<1.12,"Mature walk covers the same stride 10–12% faster / "+style.Title);
                plates.Add(MatureWalkRoute.Plate(style));
                var gait=app.MatureSteps(style);
                PumpUntil(()=>gait.IsCompleted,"independent adult shoes",15000);
                var frames=gait.GetAwaiter().GetResult();
                var samples=new HashSet<string>();
                double low=double.PositiveInfinity,high=double.NegativeInfinity;
                foreach(var frame in frames) {
                    var bytes=Pixels(frame);samples.Add(Digest(bytes));
                    double mass=0,moment=0;
                    for(int y=27;y<112;y++)for(int x=0;x<frame.PixelWidth;x++){
                        int alpha=bytes[4*(y*frame.PixelWidth+x)+3];
                        mass+=alpha;moment+=alpha*x;
                    }
                    double centerX=moment/mass;low=Math.Min(low,centerX);high=Math.Max(high,centerX);
                }
                Expect(samples.Count==MatureGait.Frames && high-low<.9,"32 distinct side-view frames keep the head registered for "+style.Title);
                double lowToe=double.PositiveInfinity,highToe=double.NegativeInfinity;
                for(int f=0;f<=4;f++){
                    var frame=frames[f];var rgba=Pixels(frame);int toe=-1;
                    for(int y=frame.PixelHeight-12;y<frame.PixelHeight;y++)for(int x=0;x<frame.PixelWidth;x++)
                        if(rgba[4*(y*frame.PixelWidth+x)+3]>96)toe=Math.Max(toe,x);
                    if(toe<0)throw new InvalidOperationException("Missing shoe in rendered adult profile");
                    double onDesktop=toe+f/(double)frames.Length*MatureGait.StrideFor(style)*frame.PixelWidth/476;
                    lowToe=Math.Min(lowToe,onDesktop);highToe=Math.Max(highToe,onDesktop);
                }
                Expect(highToe-lowToe<1.7,"The rendered toe stays planted for "+style.Title+" (spread "+(highToe-lowToe).ToString("F2")+" px)");
                foreach(var direction in new[]{west,east}) {
                    Vector origin=MatureGait.Footfall(style,direction,0);
                    double stride=MatureGait.StrideFor(style);
                    for(int f=1;f<=18;f++){
                        double phase=f/32.0;
                        Vector error=MatureGait.Footfall(style,direction,phase)-origin+direction*(phase*stride);
                        if(error.Length>.001)throw new InvalidOperationException("Planted adult sole slid during desktop travel");
                    }
                }
            }
            Expect(plates.Count==4 && plates.All(key=>key.EndsWith("-walk")),"All four mature walks keep their own side-view illustration");
            var captures=new HashSet<string>();
            foreach(var style in new[]{FlightStyle.Cruise,FlightStyle.Bank})
                foreach(bool right in new[]{true,false})
                    foreach(double t in new[]{1.5,1.73,2.1,3.6})captures.Add(RenderedFlight(sprite,t,style,right));
            Expect(captures.Count==16 && !captures.Contains(chibi),
                "An already-open flight preview changes form, banks, beats its wings and mirrors both headings");
            var pet=new PetWindow(app);
            app.AttachSceneTestPet(pet);
            try {
                pet.Show();PumpUntil(()=>pet.IsLoaded,"adult window load",4000);
                var steps=new HashSet<BitmapSource>();Rect start;
                if(!pet.TryBounds(out start))throw new InvalidOperationException("Missing adult pet bounds");
                app.WalkFrameShown+=(image,t,cycles,right)=>steps.Add(image);
                Expect(pet.WalkingMenuLabels().SequenceEqual(new[]{"向左慢行","向右慢行"}),"The mature direction submenu contains just the two horizontal commands");
                pet.WalkNow(Stroll.Plain,new Vector(0,-1));
                PumpUntil(()=>{Rect at;return steps.Count>=4 && pet.TryBounds(out at) && at.Y==start.Y && Math.Abs(at.X-start.X)>2;},"mature legacy walk starts along the desktop",11000);
                Expect(choices.Contains(pet.WalkDirection) && pet.StepPlateUnderTest.PixelHeight==320,
                    "An older upward request now walks a level route using the mature side view");
                app.State.MatureForm=false; pet.FormChanged();
                PumpUntil(()=>pet.StepPlateUnderTest!=null && pet.StepPlateUnderTest.PixelHeight==512,"chibi gait after a mid-stroll transformation",15000);
                Expect(pet.ShowingManualMovement,"Changing form mid-stroll resumes using that form's own gait");
                pet.FlyNow(FlightStyle.Bank);
                app.State.MatureForm=true;pet.FormChanged();
                Expect(pet.Flying,"Changing form in mid-flight keeps the existing bank route");
                app.State.ReducedMotion=true;pet.ApplySettings();
                Expect(!pet.ShowingManualMovement && pet.RestPlateUnderTest==app.Art("idle"),
                    "Reduced motion lands the transformed pet on its mature resting illustration");
                pet.ContactPose("pat-wing",null,true);
                Expect(pet.RestPlateUnderTest==app.Art("pat-wing"),"Reduced motion still displays the adult touch response");
                app.State.ReducedMotion=false;pet.ApplySettings();
                CheckMatureHorizontalCarry(app,pet);
            } finally {
                app.AttachSceneTestPet(null);pet.Close();
                if(Directory.Exists(folder)){
                    foreach(var name in Directory.GetFiles(folder))File.Delete(name);
                    Directory.Delete(folder);
                }
            }
        }
    }
}
