using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        internal void BeginDrapeCheck()
        {
            // This fixture supplies its own pointer samples. A stationary physical
            // pointer may enter or leave the HWND as the fixture moves it underneath.
            MouseLeftButtonDown-=Press;
            MouseMove-=Move;
            MouseLeftButtonUp-=Release;
            LostMouseCapture-=PointerCaptureLost;
            MouseLeave-=PointerLeft;
            GetWindowRect(hwnd,out pressedWindow);
            pressedAt=new NativePoint{X=pressedWindow.Left+pressedWindow.Width/2,Y=pressedWindow.Top+pressedWindow.Height*2/3};
            pressed=true;dragged=false;Touch();
        }
        internal void MoveDrapeCheck(double x,double y)
        {
            bool hadCloth=drapeAttached;
            var dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice;
            MoveHeldPointer(new NativePoint{X=pressedAt.X+(int)Math.Round(x*dpi.M11),
                Y=pressedAt.Y+(int)Math.Round(y*dpi.M22)});
            // Exercise the same frame clock as a host without DWM presentation events.
            if(!hadCloth && drapeAttached && echoSeat==null)
                CompositionTarget.Rendering-=OnMotionPresentation;
        }
        internal void ReleaseDrapeCheck()
        {
            try { pressed=false;FinishDragPlacement(); }
            finally { AttachPointerInput(); }
        }
        internal void SendPhysicalLeaveForCheck()
        {
            RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=MouseLeaveEvent});
        }
        internal bool UncapturedLeaveCancelsAfterCheck()
        {
            pressed=true;dragged=false;
            SendPhysicalLeaveForCheck();
            bool canceled=!pressed;
            pressed=false;
            return canceled;
        }
        internal string DrapeCheckState { get { return string.Format(
            "pressed={0}, dragged={1}, captured={2}, reaction={3}, base={4}, pose={5}, attached={6}, fallback={7}, visible={8}, tier={9}",
            pressed,dragged,IsMouseCaptured,dragReaction,basePose,visiblePose,drapeAttached,motionFallback.IsEnabled,IsVisible,RenderCapability.Tier>>16); } }
        internal bool HasDrape {get{return drapeAttached;}}
        internal Point DrapeCheckOffset {get{return drape.Offset;}}
        internal BitmapSource DrapePortrait()
        {
            var target=new RenderTargetBitmap(238,256,96,96,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen())
                dc.DrawRectangle(new VisualBrush(current){Stretch=Stretch.Fill},null,new Rect(0,0,238,256));
            target.Render(drawing);target.Freeze();return target;
        }
    }

    internal static partial class Checks
    {
        static Point WeightedHem(BitmapSource frame)
        {
            var data=Pixels(frame);double mass=0,xsum=0,ysum=0;
            for(int y=164;y<frame.PixelHeight;y++) for(int x=0;x<frame.PixelWidth;x++){
                var alpha=data[(y*frame.PixelWidth+x)*4+3];mass+=alpha;xsum+=x*alpha;ysum+=y*alpha;
            }
            if(mass<100000)throw new InvalidOperationException("Empty skirt render");
            return new Point(xsum/mass,ysum/mass);
        }
        static bool OuterHemFits(BitmapSource rendered,bool leftEdge)
        {
            var data=Pixels(rendered);
            int x=leftEdge?0:rendered.PixelWidth-1,ink=0;
            for(int y=rendered.PixelHeight/2;y<rendered.PixelHeight;y++)
                if(data[(y*rendered.PixelWidth+x)*4+3]>50)ink++;
            return ink<3;
        }
        static void DragSamples(PetWindow pet,int x,int y,int dx,int dy,double seconds)
        {
            var timer=Stopwatch.StartNew();double t;
            bool testedLeave=false;
            do{
                t=Math.Min(1,timer.Elapsed.TotalSeconds/seconds);
                pet.MoveDrapeCheck(x+(int)Math.Round(dx*t),y+(int)Math.Round(dy*t));
                if(!testedLeave && t>=.5){pet.SendPhysicalLeaveForCheck();testedLeave=true;}
                long frame=timer.ElapsedMilliseconds;
                PumpUntil(()=>timer.ElapsedMilliseconds>=frame+15,"cloth frame",1000);
            }while(t<1);
        }
        static void CheckDragAngles()
        {
            var pose=new DragPosture();
            pose.Move(90,0);
            for(int i=0;i<20;i++)pose.Step(new Point(800,500),1.0/60);
            Expect(pose.Pose==DragPosture.FastRight,"A quick horizontal pull unfolds the rightward flight stance");
            for(int i=0;i<40;i++)pose.Step(new Point(650,i%2==0?630:675),1.0/60);
            Expect(pose.Pose==DragPosture.FastRight,"Near-diagonal jitter keeps the horizontal posture");
            for(int i=0;i<20;i++)pose.Step(new Point(320,-700),1.0/60);
            Expect(pose.Pose==DragPosture.Lift,"A deliberate change of axis switches to the lifting portrait");
            pose.Step(new Point(15,650),1.0/60);
            Expect(pose.Pose==DragPosture.Lift,"A single opposite packet cannot flash the lowering illustration");
            for(int i=0;i<30;i++)pose.Step(new Point(),1.0/60);
            Expect(pose.Pose==DragPosture.Brace,"A held, stationary pet folds back into the carrying stance");
            pose.Reset();
            for(int i=0;i<40;i++){pose.Move(0,-1);pose.Step(new Point(0,-60),1.0/60);}
            Expect(pose.Pose==DragPosture.Lift,"A slow deliberate upward movement also selects the lift pose");
        }
        internal static void CheckDragDrape(string profile)
        {
            CheckDragAngles();
            var spring=new DrapeSpring();
            for(int i=0;i<30;i++){spring.Move(12,0);spring.Step(1.0/60,true);}
            double before=spring.Offset.X;
            spring.Move(-12,0);spring.Step(1.0/60,true);
            Expect(before<-.08 && spring.Offset.X<-.075,"Reversal retains skirt momentum on the first frame");
            for(int i=0;i<45;i++){spring.Move(-12,0);spring.Step(1.0/60,true);}
            Expect(spring.Offset.X>.08,"Fabric crosses the body smoothly and trails leftward travel");
            var dir=Path.Combine(profile,"drape");Directory.CreateDirectory(dir);
            var app=new Companion(dir);app.State.Roam=false;app.State.Quiet=true;app.State.AlwaysOnTop=false;
            var art=new HashSet<string>();
            foreach(string key in new[]{DragPosture.Brace,DragPosture.FastLeft,DragPosture.FastRight,DragPosture.Lift,DragPosture.Drop}){
                var portrait=app.Art(key);
                Expect(art.Add(Digest(Pixels(portrait))),"Distinct carried posture artwork: "+key);
            }
            var pet=new PetWindow(app);
            try{
                pet.Show();pet.UpdateLayout();
                // Place the test window away from the physical monitor's edge.
                var area=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                pet.MoveEchoUnderTest(area.Left+area.Width/2-150,area.Top+area.Height/2-180);
                pet.BeginDrapeCheck();DragSamples(pet,0,0,-86,0,.32);DragSamples(pet,-86,0,169,0,.55);var right=pet.DrapePortrait();var rightBend=pet.DrapeCheckOffset;
                string rightState=pet.DrapeCheckState;
                Rect rightWindow;if(!pet.TryBounds(out rightWindow))throw new Exception("No native drag window");
                DragSamples(pet,83,0,-164,0,.54);var left=pet.DrapePortrait();
                Rect leftWindow;if(!pet.TryBounds(out leftWindow))throw new Exception("No native drag window");
                var hemR=WeightedHem(right);var hemL=WeightedHem(left);
                Expect(leftWindow.X+70<rightWindow.X && hemL.X>hemR.X+7,
                    "Actual HWND moves in both directions and the rendered lower hem changes sides ("+
                    (rightWindow.X-leftWindow.X).ToString("F0")+" px travel; hem "+hemR.X.ToString("F1")+" / "+hemL.X.ToString("F1")+"; bend "+rightBend.X.ToString("F3")+" / "+pet.DrapeCheckOffset.X.ToString("F3")+"; right: "+rightState+"; left: "+pet.DrapeCheckState+")");
                var a=Pixels(right);var b=Pixels(left);long head=0,hem=0;
                for(int i=0;i<a.Length;i++){
                    int y=i/4/238;
                    if(y<110)head+=Math.Abs(a[i]-b[i]);else if(y>164)hem+=Math.Abs(a[i]-b[i]);
                }
                Expect(head<hem*.03 && pet.DisplayedEchoPose=="drag-brace","Hair, eyes and hands stay registered through the turn ("+head+" / "+hem+", "+pet.DisplayedEchoPose+")");
                DragSamples(pet,-81,0,280,0,.30);
                Expect(pet.RestPlateUnderTest==app.Art(DragPosture.FastRight) && pet.DisplayedEchoPose==DragPosture.FastRight && pet.DrapeCheckOffset.X<-.04,
                    "Fast right drag switches the actual pet and its cloth trails left");
                Expect(OuterHemFits(pet.DrapePortrait(),true),"The windblown left hem stays inside the rendered portrait at speed");
                DragSamples(pet,199,0,-315,0,.34);
                Expect(pet.RestPlateUnderTest==app.Art(DragPosture.FastLeft) && pet.DisplayedEchoPose==DragPosture.FastLeft && pet.DrapeCheckOffset.X>.04,
                    "Reversing fast drag selects the other original pose and its cloth trails right");
                Expect(OuterHemFits(pet.DrapePortrait(),false),"The windblown right hem stays inside the rendered portrait at speed");
                DragSamples(pet,-116,0,0,-121,.34);var up=pet.DrapePortrait();
                Expect(pet.DisplayedEchoPose==DragPosture.Lift && pet.DrapeCheckOffset.Y>.012,"Raising the pet changes the portrait and the fabric trails downward");
                DragSamples(pet,-116,-121,12,188,.4);var down=pet.DrapePortrait();
                Expect(pet.DisplayedEchoPose==DragPosture.Drop && pet.DrapeCheckOffset.Y<-.012 && Digest(Pixels(up))!=Digest(Pixels(down)),
                    "Lowering the pet changes the rendered portrait while the fabric floats upward");
                PumpUntil(()=>pet.DisplayedEchoPose==DragPosture.Brace,"holding still folds wings",2500);
                pet.ReleaseDrapeCheck();
                PumpUntil(()=>!pet.HasDrape,"landing cloth settles",3000);
                Expect(pet.RestPlateUnderTest==app.Art("drag-land") && pet.DisplayedEchoPose=="drag-land","Release settles both axes and retires the composition callback");
                Expect(pet.UncapturedLeaveCancelsAfterCheck(),"Physical mouse-leave cancellation resumes after the synthetic drag");
                app.State.ReducedMotion=true;pet.ApplySettings();pet.BeginDrapeCheck();pet.MoveDrapeCheck(-30,12);
                Expect(!pet.HasDrape,"Reduced motion keeps the illustrated pickup without dynamic deformation");pet.ReleaseDrapeCheck();
                app.State.ReducedMotion=false;
                var echo=new PetWindow(app,new EchoSeat{Id=1});
                try{
                    echo.Show();echo.UpdateLayout();echo.BeginDrapeCheck();
                    DragSamples(echo,0,0,-270,0,.30);
                    Expect(echo.DisplayedEchoPose==DragPosture.FastLeft && echo.HasDrape && echo.DrapeCheckOffset.X>.02 && !pet.HasDrape,
                        "A dragged echo displays its own directional portrait and spring while the main pet stays at rest");
                    echo.ReleaseDrapeCheck();
                }finally{echo.Close();}
            }finally{
                pet.Close();
                if(Directory.Exists(dir)){foreach(var f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);}
            }
        }
    }
}
