using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal sealed class MatureWalkRoute
    {
        internal Point Finish;
        internal Vector Heading;
        internal double Cycles;
        internal static MatureWalkRoute Plan(Rect bounds, Point start, double stride, Random random, Vector? requested=null)
        {
            if (stride<=0 || bounds.IsEmpty) return null;
            double desiredCycles = random.Next(7,13)*.5;
            double left = Math.Max(0,start.X-bounds.Left), right = Math.Max(0,bounds.Right-start.X);
            // A legacy diagonal keeps its horizontal heading. Old depth-only requests
            // use the same available space as an ordinary stroll.
            int sign = requested.HasValue ? Math.Sign(requested.Value.X) : 0;
            if (sign==0) {
                double distance=desiredCycles*stride;
                if (Math.Min(left,right)>=distance || left==right) sign=random.Next(2)==0 ? -1 : 1;
                else sign=left>right ? -1 : 1;
            }
            double room=sign<0 ? left : right;
            double cycles = Math.Floor(2*Math.Min(room/stride,desiredCycles))*.5;
            if(cycles<.5) return null;
            return new MatureWalkRoute { Heading=new Vector(sign,0), Cycles=cycles,
                Finish=new Point(start.X+sign*cycles*stride,start.Y) };
        }

        internal static string Plate(Stroll style)
        {
            string prop=style==Stroll.Lantern ? "lantern" : style==Stroll.Flowers ? "posy" : style==Stroll.Letters ? "mail" : "plain";
            return "mature-pace-"+prop+"-walk";
        }
    }

    internal sealed partial class PetWindow
    {
        internal void FormChanged()
        {
            // A bake from the former shape may still complete after this dispatcher turn.
            // Cancel its request, while retaining the logical pose and active flight route.
            bool resumeWalk=walking || waitingForWalk;
            bool manual=manualWalk || waitingForManualWalk;
            var style=waitingForWalk ? requestedStroll : WalkingStyle;
            var direction=requestedWalkDirection;
            string pose=visiblePose ?? basePose;
            EndWalk();
            preparingWalk=null;preparedStyle=null;walkFrames=null;
            walkingSprite.Source=null;LayerOpacity(steps,0,false);
            LayerOpacity(atRest,Flying?0:1,false);
            EndDrape();
            if(pressed && dragged && dragReaction){BeginDrape();drapePointer=dragPointer;}
            ResetGesture();
            visiblePose=null;DisplayPose(resumeWalk?basePose:pose);
            if(Flying && flightSprite!=null) flightSprite.InvalidateVisual();
            UpdateMotion(true);
            if(resumeWalk && IsVisible && !app.State.ReducedMotion) BeginWalk(manual,style,app.State.MatureForm?direction:null);
        }

        Stroll requestedStroll;
        Vector? requestedWalkDirection;
        internal Vector WalkDirection {get;private set;}
        void AddMatureWalkMenu(ContextMenu menu)
        {
            if(!app.State.MatureForm)return;
            var branch=new MenuItem {Header="左右漫步",IsEnabled=CanWalk(),Padding=new Thickness(6,4,14,4)};
            string[] words={"向左慢行","向右慢行"};
            Vector[] headings={new Vector(-1,0),new Vector(1,0)};
            for(int i=0;i<words.Length;i++){
                var direction=headings[i];
                var item=new MenuItem { Header=words[i] };
                item.Click+=delegate{AfterMenuClick(menu,delegate { WalkNow(Stroll.Plain,direction); });};
                branch.Items.Add(item);
            }
            menu.Items.Add(branch);
        }
    }

    public sealed partial class Companion
    {
        readonly Dictionary<string,WeakReference> adultStrips = new Dictionary<string,WeakReference>();
        readonly Dictionary<string,Task<BitmapSource[]>> adultBakes = new Dictionary<string,Task<BitmapSource[]>>();

        internal Task<BitmapSource[]> MatureSteps(Stroll style)
        {
            string key=MatureWalkRoute.Plate(style);
            WeakReference weak;
            if(adultStrips.TryGetValue(key,out weak)) {
                var ready=weak.Target as BitmapSource[];
                if(ready!=null) return Task.FromResult(ready);
            }
            Task<BitmapSource[]> pending;
            if(adultBakes.TryGetValue(key,out pending)) return pending;
            pending=MakeMatureSteps(key,Art(key),style);
            adultBakes[key]=pending;
            return pending;
        }

        async Task<BitmapSource[]> MakeMatureSteps(string key,BitmapSource art,Stroll style)
        {
            await walkOven.WaitAsync();
            try {
                var frames=await Task.Run(()=>MatureStride.Render(art,style,new Vector(1,0)));
                adultStrips[key]=new WeakReference(frames);
                return frames;
            } finally { adultBakes.Remove(key);walkOven.Release(); }
        }
    }

    internal static class MatureGait
    {
        internal const int Frames=32;
        internal static double StrideFor(Stroll style)
        { return style==Stroll.Lantern ? 36 : style==Stroll.Flowers ? 38 : style==Stroll.Letters ? 47 : 43; }
        internal static double PeriodFor(Stroll style)
        { return style==Stroll.Lantern ? 1.87 : style==Stroll.Flowers ? 1.98 : style==Stroll.Letters ? 1.58 : 1.75; }

        internal static Vector Footfall(Stroll style,Vector direction,double phase)
        {
            double travel=WalkCycle.ShoeX(phase)*StrideFor(style)/WalkCycle.Stride;
            double clearance=style==Stroll.Flowers ? 1.8 : style==Stroll.Lantern ? 2.1 : style==Stroll.Letters ? 3.2 : 2.6;
            return direction*travel-new Vector(0,WalkCycle.ShoeLift(phase)*clearance/WalkCycle.Clearance);
        }
    }
}
