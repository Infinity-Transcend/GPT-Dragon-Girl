using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal enum FlightStyle { Cruise, Bank }
    // Coordinates cover the part of the monitor in which the window's top-left
    // corner can move. A cubic stays inside the convex hull of its four controls.
    internal sealed class FlightRoute
    {
        internal readonly Point Start, Finish, Lift, Approach;
        internal readonly double Duration;
        Point turn;
        Vector tangent;
        bool turning;
        internal bool Right { get { return Finish.X >= Start.X; } }

        internal FlightRoute(Point start, Point lift, Point approach, Point finish, double duration)
        { Start = start; Lift = lift; Approach = approach; Finish = finish; Duration = duration; }

        internal static double Unit(double x) { return Math.Max(0,Math.Min(1,x)); }
        internal static double Ease(double x) { x=Unit(x); return x*x*(3-2*x); }

        private static double Offset(double at, double low, double high, double preferred, Random rng)
        {
            double ahead=high-at, behind=at-low;
            int direction=at<=low+.45*preferred ? 1 : at>=high-.45*preferred ? -1 : (rng.Next(2)==0 ? 1 : -1);
            double room=direction>0 ? ahead : behind;
            if (room < Math.Min(preferred*.5, (high-low)*.3)) { direction=-direction; room=direction>0 ? ahead : behind; }
            return at+direction*Math.Min(preferred,room);
        }

        internal static FlightRoute Plan(Rect space, Point start, double scale, Random random,FlightStyle style=FlightStyle.Cruise)
        {
            int path=random.Next(4);
            double x=Offset(start.X,space.Left,space.Right,(path==0 ? 25+45*random.NextDouble() : 175+185*random.NextDouble())*scale,random);
            double y=Offset(start.Y,space.Top,space.Bottom,(path==1 ? 15+30*random.NextDouble() : 80+130*random.NextDouble())*scale,random);
            double dx=x-start.X;
            double arch=(65+random.NextDouble()*100)*scale;
            var a=new Point(start.X+.14*dx,Math.Max(space.Top, start.Y-arch));
            var b=new Point(start.X+.75*dx,Math.Max(space.Top, Math.Min(start.Y, y)-arch));
            double length=(a-start).Length+(b-a).Length+(new Point(x,y)-b).Length;
            var route=new FlightRoute(start,a,b,new Point(x,y),1.35+Math.Max(2.5,Math.Min(5.9,length/(95*scale)))+(style==FlightStyle.Bank?1.25:0));
            if(style==FlightStyle.Bank){
                // Two joined cubic arcs share one tangent at the bank. Keeping each
                // control point on the monitor also bounds every interpolated frame.
                double midX=(start.X+x)*.5,midY=(start.Y+y)*.5;
                double bowX=(space.Right-midX>midX-space.Left?1:-1)*.42*arch;
                double bowY=midY-space.Top>.6*arch?-arch:arch;
                route.turn=new Point(Math.Min(space.Right,Math.Max(space.Left,midX+bowX)),
                    Math.Min(space.Bottom,Math.Max(space.Top,midY+bowY)));
                double reachX=Math.Min(route.turn.X-space.Left,space.Right-route.turn.X);
                double reachY=Math.Min(route.turn.Y-space.Top,space.Bottom-route.turn.Y);
                route.tangent=new Vector(Math.Max(-reachX,Math.Min(reachX,dx*.17)),Math.Max(-reachY,Math.Min(reachY,(y-start.Y)*.12)));
                route.turning=true;
            }
            return route;
        }

        internal Point At(double seconds)
        {
            double t=Ease((seconds-.26)/(Duration-.72));
            if(!turning) return Cubic(Start,Lift,Approach,Finish,t);
            return t<=.5 ? Cubic(Start,Lift,turn-tangent,turn,2*t) : Cubic(turn,turn+tangent,Approach,Finish,2*t-1);
        }
        static Point Cubic(Point a,Point b,Point c,Point d,double t)
        {
            double s=1-t;
            return new Point(s*s*s*a.X+3*s*s*t*b.X+3*s*t*t*c.X+t*t*t*d.X,
                s*s*s*a.Y+3*s*s*t*b.Y+3*s*t*t*c.Y+t*t*t*d.Y);
        }
    }

    internal sealed class FlightSprite : FrameworkElement
    {
        readonly Companion app;
        BitmapSource body,wing,crouch;
        BitmapSource[] feathers,cloth,dance;
        readonly Dictionary<string,BitmapSource[]> matureArt = new Dictionary<string,BitmapSource[]>();
        FlightStyle style;
        readonly LinearGradientBrush nearEdge = new LinearGradientBrush(Colors.White,Colors.Transparent,new Point(222,0),new Point(275,0)) {
            MappingMode=BrushMappingMode.Absolute
        };
        double seconds=1.15,total=5;
        bool right=true;

        internal FlightSprite(Companion app)
        {
            this.app=app;
            IsHitTestVisible=false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        }

        void PrepareSmallForm()
        {
            if(body!=null)return;
            body=app.Art("flight-body"); wing=app.Art("flight-wing"); crouch=app.Art("flight-crouch");
            feathers=Strips(wing,8); cloth=Strips(body,10);
            dance=Strips(app.Art("flight-dance-body"),12);
        }

        static BitmapSource[] Strips(BitmapSource art,int n)
        {
            var result=new BitmapSource[n];
            for (int i=0;i<n;i++) {
                int x=i*art.PixelWidth/n;
                var part=new CroppedBitmap(art,new Int32Rect(x,0,(i+1)*art.PixelWidth/n-x,art.PixelHeight));
                part.Freeze(); result[i]=part;
            }
            return result;
        }

        internal void Frame(double elapsed,double duration,bool facesRight,FlightStyle pose=FlightStyle.Cruise)
        { seconds=elapsed; total=duration; right=facesRight; style=pose; InvalidateVisual(); }

        // Each span shares its boundary with its neighbour. The delayed outer
        // membrane bends while the shoulder remains attached to the body.
        static void DrawStrips(DrawingContext dc, BitmapSource[] slices, double width, double height, Func<double,double> offset)
        {
            double start=0, ya=offset(0);
            int pixels=0;
            foreach(var slice in slices) pixels+=slice.PixelWidth;
            foreach(var slice in slices) {
                double end=start+width*slice.PixelWidth/pixels, yb=offset(end/width);
                double slope=(yb-ya)/(end-start);
                dc.PushTransform(new MatrixTransform(1,slope,0,1,start,ya));
                dc.DrawImage(slice,new Rect(0,0,(end-start)+.28,height));
                dc.Pop(); start=end; ya=yb;
            }
        }

        void Wing(DrawingContext dc,bool far,double phase,double beat,double effort)
        {
            double lift=Math.Sin(phase+(far?.14:0)), follow=Math.Cos(phase-.35);
            double angle=far?-10+19*lift*effort : -6+26*lift*effort;
            bool bank=style==FlightStyle.Bank;
            if(bank) angle+=(far?-1:1)*6*Math.Sin(2*Math.PI*seconds/total);
            dc.PushTransform(new TranslateTransform(bank?(far?290:274):(far?304:279),bank?230:(far?249:246)));
            if (far) dc.PushTransform(new ScaleTransform(-1,1));
            dc.PushTransform(new RotateTransform(angle));
            double span=bank?(far?145:215):(far?159:229);
            double height=(far?119:153)*(1+.13*lift*effort);
            dc.PushTransform(new TranslateTransform(-span*.953,-height*.89));
            DrawStrips(dc,feathers,span,height,u=>(1-u)*(1-u)*(8.7*follow*effort+3*beat));
            dc.Pop(); dc.Pop();
            if(far) dc.Pop();
            dc.Pop();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            DrawFrame(dc,ActualWidth,ActualHeight);
        }

        internal void DrawFrame(DrawingContext dc,double width,double height)
        {
            double s=Math.Min(width/476.0,height/512.0);
            if(s<=0) return;
            if(app.State.MatureForm){DrawMatureFrame(dc,width,height,s);return;}
            PrepareSmallForm();
            dc.PushTransform(new TranslateTransform((width-476*s)*.5,(height-512*s)*.5));
            dc.PushTransform(new ScaleTransform(s,s));
            if(!right) dc.PushTransform(new MatrixTransform(-1,0,0,1,476,0));
            double air=FlightRoute.Ease((seconds-.22)/.32)*FlightRoute.Ease((total-seconds-.18)/.39);
            if(air<1) {
                dc.PushOpacity(1-air);
                double tuck=seconds<total*.5 ? Math.Sin(Math.PI*FlightRoute.Unit(seconds/.53)) :
                    Math.Sin(Math.PI*FlightRoute.Unit((total-seconds)/.6));
                dc.PushTransform(new ScaleTransform(1+.02*tuck,1-.034*tuck,238,501));
                dc.DrawImage(crouch,new Rect(0,0,476,512));
                dc.Pop(); dc.Pop();
            }
            if(air>0 && style==FlightStyle.Bank) {
                double u=FlightRoute.Unit(seconds/total), envelope=Math.Sin(Math.PI*u);
                double phase=seconds*2*Math.PI/1.28-.48*Math.Sin(seconds*2*Math.PI/total);
                double coast=FlightRoute.Ease((u-.29)/.19)*(1-FlightRoute.Ease((u-.61)/.21));
                double effort=1-.86*coast,beat=Math.Sin(phase-.64)*effort;
                dc.PushOpacity(air);
                dc.PushTransform(new TranslateTransform(0,(1-air)*54+3.7*beat));
                dc.PushTransform(new RotateTransform(11*Math.Sin(2*Math.PI*u)*envelope+beat*.9,247,258));
                Wing(dc,true,phase+.12,beat,effort);
                Wing(dc,false,phase,beat,effort);
                dc.PushTransform(new TranslateTransform(59,91));
                DrawStrips(dc,dance,359,363,v=>(1-v)*(1-v)*(5*Math.Sin(phase-.9)*effort+4.1*Math.Sin(2*Math.PI*u-.31)));
                dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
            } else if(air>0) {
                dc.PushOpacity(air);
                double u=FlightRoute.Unit(seconds/total), phase=seconds*2*Math.PI/.88-.85;
                // A travelling dragon powers through launch, extends her wings
                // briefly during cruise, then uses stronger braking strokes.
                double glide=FlightRoute.Ease((u-.33)/.15)*(1-FlightRoute.Ease((u-.64)/.15));
                double effort=1-.87*glide, beat=Math.Sin(phase-.47)*effort;
                dc.PushTransform(new TranslateTransform(0,(1-air)*43+2.8*beat));
                dc.PushTransform(new RotateTransform(-4.0*Math.Sin(2*Math.PI*u)+1.25*beat,265,264));
                Wing(dc,true,phase,beat,effort);
                Wing(dc,false,phase,beat,effort);
                dc.PushTransform(new TranslateTransform(29,78));
                DrawStrips(dc,cloth,414,366,v=>Math.Pow(1-v,2)*(4.1*Math.Sin(phase-1.18)*effort+2.2*Math.Sin(seconds*3)));
                dc.Pop();
                // The near membrane sweeps in front of the streaming hair and
                // skirts. Its root stays under the shoulder and the hair braid.
                dc.PushOpacityMask(nearEdge);
                Wing(dc,false,phase,beat,effort);
                dc.Pop();
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            if(!right) dc.Pop();
            dc.Pop();dc.Pop();
        }

        // Mature poses are complete illustrations. The leading tips of the membranes
        // displace first, while the face and sternum stay registered to the flight path.
        struct FlightRegistration
        {
            internal Point Face,Foot;
            internal FlightRegistration(double faceX,double faceY,double footX,double footY){
                Face=new Point(faceX,faceY);Foot=new Point(footX,footY);
            }
            internal FlightRegistration Blend(FlightRegistration to,double t){
                return new FlightRegistration(Face.X+(to.Face.X-Face.X)*t,Face.Y+(to.Face.Y-Face.Y)*t,
                    Foot.X+(to.Foot.X-Foot.X)*t,Foot.Y+(to.Foot.Y-Foot.Y)*t);
            }
            internal MatrixTransform RegisterTo(FlightRegistration target){
                var axis=Foot-Face;var next=target.Foot-target.Face;
                double length=axis.LengthSquared;
                double c=(axis.X*next.X+axis.Y*next.Y)/length;
                double s=(axis.X*next.Y-axis.Y*next.X)/length;
                return new MatrixTransform(c,s,-s,c,target.Face.X-c*Face.X+s*Face.Y,target.Face.Y-s*Face.X-c*Face.Y);
            }
        }
        static readonly FlightRegistration adultStand=new FlightRegistration(241,82,237,490);
        static readonly FlightRegistration adultRise=new FlightRegistration(241,83,224,458);
        static readonly FlightRegistration adultGlide=new FlightRegistration(390,130,214,489);
        static readonly FlightRegistration adultBank=new FlightRegistration(287,75,197,487);
        static readonly FlightRegistration adultLand=new FlightRegistration(249,115,234,485);
        void DrawMaturePlate(DrawingContext dc,string key,double opacity,double wave,double bank,double drift,
            FlightRegistration source,FlightRegistration target)
        {
            if(opacity<=.001)return;
            BitmapSource[] parts;
            if(!matureArt.TryGetValue(key,out parts)){
                const int count=24;
                var artwork=app.Art(key);
                parts=new BitmapSource[count];
                for(int i=0;i<count;i++){
                    int x=Math.Max(0,i*artwork.PixelWidth/count-1);
                    int end=Math.Min(artwork.PixelWidth,(i+1)*artwork.PixelWidth/count+1);
                    var tile=new CroppedBitmap(artwork,new Int32Rect(x,0,end-x,artwork.PixelHeight));
                    tile.Freeze();parts[i]=tile;
                }
                matureArt.Add(key,parts);
            }
            dc.PushOpacity(Math.Sqrt(FlightRoute.Ease((opacity-.24)/.52)));
            dc.PushTransform(source.RegisterTo(target));
            if(key=="mature-bank")dc.PushTransform(new MatrixTransform(-1,0,0,1,476,0));
            Func<double,double> bend=delegate(double u){
                double distance=Math.Min(1,Math.Abs(u-.50)*2);
                double weight=FlightRoute.Ease((distance-.25)/.67);
                return weight*(wave*(.68+.32*distance)+bank*(u-.5)*2)+drift*distance*distance;
            };
            // Include real adjacent source pixels in each slice; butt-joined
            // antialiased strips otherwise leave hairline seams at desktop DPI.
            for(int i=0;i<parts.Length;i++){
                double x=Math.Max(0,i*476/parts.Length-1);
                double end=Math.Min(476,(i+1)*476/parts.Length+1);
                double startY=bend(x/476),slope=(bend(end/476)-startY)/(end-x);
                dc.PushTransform(new MatrixTransform(1,slope,0,1,x,startY));
                dc.DrawImage(parts[i],new Rect(0,0,end-x,512));
                dc.Pop();
            }
            if(key=="mature-bank")dc.Pop();
            dc.Pop();dc.Pop();
        }

        void DrawMatureFrame(DrawingContext dc,double width,double height,double scale)
        {
            double t=FlightRoute.Unit(seconds/total);
            double depart=FlightRoute.Ease(seconds/.55);
            double airborne=FlightRoute.Ease((seconds-.46)/.57);
            double descend=FlightRoute.Ease((seconds-total+1.28)/.61);
            double settle=FlightRoute.Ease((seconds-total+.53)/.53);
            bool turning=style==FlightStyle.Bank;
            double phase=seconds*2*Math.PI/(turning?1.61:1.33);
            double glide=FlightRoute.Ease((t-.29)/.17)*(1-FlightRoute.Ease((t-.66)/.20));
            double effort=(1-.82*glide)*depart*(1-settle);
            double bank=(turning?8.2:2.4)*Math.Sin(2*Math.PI*t)*Math.Sin(Math.PI*t);
            dc.PushTransform(new TranslateTransform((width-476*scale)*.5,(height-512*scale)*.5));
            dc.PushTransform(new ScaleTransform(scale,scale));
            if(!right)dc.PushTransform(new MatrixTransform(-1,0,0,1,476,0));
            double room=1-.19*depart*(1-settle)-.03*Math.Sin(Math.PI*airborne);
            dc.PushTransform(new ScaleTransform(room,room,238,330));
            dc.PushTransform(new TranslateTransform(0,-6*effort+2.1*effort*Math.Sin(phase-.5)));
            dc.PushTransform(new RotateTransform(bank,238,302));
            double wave=15*effort*Math.Sin(phase);
            double tail=3.0*effort*Math.Sin(phase-.84);
            var cruise=turning?adultBank:adultGlide;
            var registered=adultStand.Blend(adultRise,depart).Blend(cruise,airborne).Blend(adultLand,descend).Blend(adultStand,settle);
            DrawMaturePlate(dc,"mature-idle",1-depart+settle,0,0,0,adultStand,registered);
            DrawMaturePlate(dc,"mature-ascend",depart*(1-airborne),wave*.72,bank,tail,adultRise,registered);
            DrawMaturePlate(dc,turning?"mature-bank":"mature-glide",airborne*(1-descend),wave,bank,tail,cruise,registered);
            DrawMaturePlate(dc,"mature-descend",descend*(1-settle),wave*.58,bank,tail,adultLand,registered);
            dc.Pop();dc.Pop();dc.Pop();
            if(!right)dc.Pop();
            dc.Pop();dc.Pop();
        }
    }
}
