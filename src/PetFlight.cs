using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal event Action<double,double,bool,FlightStyle> FlightFrameShown;
        internal void ShowFlightFrame(double seconds,double total,bool right,FlightStyle style)
        {
            var handler=FlightFrameShown;
            if(handler!=null) handler(seconds,total,right,style);
        }
    }

    internal sealed partial class PetWindow
    {
        FlightSprite flightSprite;
        FlightRoute flight;
        readonly Stopwatch flightWatch=new Stopwatch();
        bool manualFlight;
        FlightStyle flightStyle;
        FlightStyle? lastAutoFlight;
        internal bool Flying { get { return flight!=null; } }

        public void FlyNow(FlightStyle style=FlightStyle.Cruise)
        {
            if(Flying && flightStyle==style) return;
            EndFlight(false);
            InterruptOwnScene();
            if(!IsVisible) Show();
            if(app.State.ReducedMotion) { Say("现在开着减少动态效果。等你想看，我再展翅。",basePose); return; }
            if(basePose=="sleep" || basePose=="focus") { Say(basePose=="sleep"?"我先把这场梦做完，醒来再陪你飞。":"等这段专注结束，我再给你看翅膀。",basePose); return; }
            ++activityVersion;
            EndWalk();
            if(!initialized) Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate { BeginFlight(true,style); }));
            else BeginFlight(true,style);
        }

        void BeginFlight(bool manual,FlightStyle requested=FlightStyle.Cruise)
        {
            if(!CanWalk() || menuOpen || (!manual && !app.State.Roam)) return;
            NativeRect rect;
            if(!GetWindowRect(hwnd,out rect)) return;
            NativeRect a=WorkArea(MonitorFromWindow(hwnd,2));
            int w=a.Width-rect.Width, h=a.Height-rect.Height;
            ScheduleWalk();
            if(w<0 || h<0 || (w<4 && h<4)) {
                if(manual) Say("这里留给翅膀的地方有点小。把我调小一点，再飞好不好？","idle");
                return;
            }
            var space=new Rect(a.Left,a.Top,w,h);
            var origin=new Point(Math.Max(a.Left,Math.Min(a.Left+w,rect.Left)),Math.Max(a.Top,Math.Min(a.Top+h,rect.Top)));
            pixelsPerUnit=rect.Width/DesignWidth;
            flightStyle=manual ? requested : lastAutoFlight.HasValue ?
                (lastAutoFlight.Value==FlightStyle.Bank?FlightStyle.Cruise:FlightStyle.Bank) :
                (random.Next(2)==0?FlightStyle.Cruise:FlightStyle.Bank);
            if(!manual) lastAutoFlight=flightStyle;
            flight=FlightRoute.Plan(space,origin,pixelsPerUnit,random,flightStyle);
            manualFlight=manual;
            if(flightSprite==null) {
                flightSprite=new FlightSprite(app);
                puppet.Children.Add(flightSprite);
            }
            poseTimer.Stop(); speechTimer.Stop(); balloon.Visibility=Visibility.Collapsed;
            particles.Children.Clear();
            flightSprite.Visibility=Visibility.Visible;
            flightSprite.BeginAnimation(OpacityProperty,null); flightSprite.Opacity=0;
            flightSprite.Frame(0,flight.Duration,flight.Right,flightStyle);
            LayerOpacity(atRest,0,true); LayerOpacity(steps,0,false); LayerOpacity(flightSprite,1,true);
            previousWindowX=rect.Left; lastFlightY=rect.Top;
            lastFlightRender=TimeSpan.MinValue;
            if(echoSeat==null)app.ShowFlightFrame(0,flight.Duration,flight.Right,flightStyle);
            flightWatch.Restart();
            CompositionTarget.Rendering+=OnFlightRender;
        }

        int lastFlightY;
        TimeSpan lastFlightRender;
        void OnFlightRender(object sender,EventArgs args)
        {
            if(!Flying) return;
            var now=((RenderingEventArgs)args).RenderingTime;
            if(lastFlightRender==now) return;
            lastFlightRender=now;
            if(!IsVisible || app.State.ReducedMotion || (!manualFlight && (!app.State.Roam || IsMouseOver))) {
                EndFlight(false); return;
            }
            double seconds=flightWatch.Elapsed.TotalSeconds;
            Point p=flight.At(seconds);
            int x=(int)Math.Round(p.X),y=(int)Math.Round(p.Y);
            if(x!=previousWindowX || y!=lastFlightY) {
                SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,MoveFlags);
                previousWindowX=x; lastFlightY=y;
            }
            gaitOffset.X=(p.X-x)/pixelsPerUnit; gaitOffset.Y=(p.Y-y)/pixelsPerUnit;
            flightSprite.Frame(seconds,flight.Duration,flight.Right,flightStyle);
            if(seconds>=flight.Duration) EndFlight(true);
            else if(echoSeat==null)app.ShowFlightFrame(seconds,flight.Duration,flight.Right,flightStyle);
        }

        void EndFlight(bool landed)
        {
            if(!Flying) return;
            var previousFlight=flight;
            flight=null; manualFlight=false;
            CompositionTarget.Rendering-=OnFlightRender;
            flightWatch.Reset(); gaitOffset.X=0; gaitOffset.Y=0;
            ResetGesture(); DisplayPose(basePose,false);
            bool blend=landed && initialized && IsVisible && !app.State.ReducedMotion;
            LayerOpacity(atRest,1,blend); LayerOpacity(flightSprite,0,blend);
            if(echoSeat==null)app.ShowFlightFrame(previousFlight.Duration,previousFlight.Duration,previousFlight.Right,flightStyle);
            ScheduleWalk(); ScheduleGesture();
        }
    }
}
