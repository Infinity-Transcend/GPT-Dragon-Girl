using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        readonly EchoSeat echoSeat;
        readonly TouchRhythm echoPats=new TouchRhythm();
        string duetPose;
        readonly Stopwatch duetMove=new Stopwatch();
        Rect duetOrigin;
        Point duetDestination;
        internal int EchoId {get{return echoSeat==null?0:echoSeat.Id;}}
        void InterruptOwnScene(){if(echoSeat==null)app.InterruptScene();}
        void PatHere(int count,TouchArea area=TouchArea.Any){if(echoSeat==null)app.HeadPat(count,area);else app.PatEcho(this,echoPats,count,area);}

        void OpenEchoMenu(ContextMenu menu)
        {
            menu.Items.Add(new MenuItem{Header=Companion.EchoName(EchoId)+" · 分身",IsEnabled=false});
            AddCommand(menu,"摸摸头","♡",delegate{PatHere(1);});
            var walk=AddCommand(menu,"独自散步","♧",delegate{AfterMenuClick(menu,delegate{WalkNow();});});
            AddMatureWalkMenu(menu);
            var fly=AddCommand(menu,"乘风回旋","✧",delegate{AfterMenuClick(menu,delegate{FlyNow(FlightStyle.Bank);});});
            walk.IsEnabled=fly.IsEnabled=CanWalk();
            AddCommand(menu,"回到本体身旁","⌂",delegate{app.PlaceNewEcho(this);app.Save();});
            AddCommand(menu,"收回这个分身","☾",delegate{AfterMenuClick(menu,delegate{app.RemoveEcho(EchoId);});});
            menuOpen=true;openMenu=menu;
            menu.Closed+=delegate{menuOpen=false;openMenu=null;lastInput=DateTime.UtcNow;};menu.IsOpen=true;
        }
        internal bool TryBounds(out Rect bounds)
        {
            NativeRect r;
            if(initialized && IsVisible && GetWindowRect(hwnd,out r)){
                bounds=new Rect(r.Left,r.Top,r.Width,r.Height);return true;
            }
            bounds=Rect.Empty;return false;
        }
        internal void StoreEchoPosition()
        {
            NativeRect r;
            if(echoSeat!=null && initialized && GetWindowRect(hwnd,out r)){echoSeat.Left=r.Left;echoSeat.Top=r.Top;}
        }
        internal void MoveBeside(PetWindow primary)
        {
            Rect anchor;NativeRect me;
            if(!primary.TryBounds(out anchor) || !GetWindowRect(hwnd,out me))return;
            Touch();
            NativeRect area=WorkArea(MonitorFromWindow(primary.hwnd,2));
            double gap=anchor.Width*.87, step=me.Height*.74;
            // Respect the selected screen. Lay out as a row where possible; narrower
            // screens get a second row without placing all three on top of the main pet.
            double east=area.Right-anchor.Right,west=anchor.Left-area.Left;
            int sign=east>west?1:-1, slots=Math.Min(3,(int)(Math.Max(west,east)/Math.Max(1,gap)));
            double x=anchor.Left, y=anchor.Top;
            int n=EchoId;
            if(n<=slots)x+=sign*n*gap;
            else{
                int column=(n-slots-1)%(slots+1),row=1+(n-slots-1)/(slots+1);
                y+=(anchor.Top-area.Top>area.Bottom-anchor.Bottom?-1:1)*row*step;
                x+=sign*column*gap;
            }
            MoveClamped(me.At((int)Math.Round(x),(int)Math.Round(y)),area);
            StoreEchoPosition();
        }
        internal bool AcceptsDuet { get {
            return initialized && IsVisible && !pressed && !menuOpen && !tapRun.Active &&
                !manualWalk && !manualFlight && !waitingForManualWalk &&
                basePose=="idle" && (visiblePose=="drag-land" || (balloon.Visibility!=Visibility.Visible && !poseTimer.IsEnabled));
        }}
        DateTime droppedAt;
        internal bool RecentlyDropped {get{return (DateTime.UtcNow-droppedAt).TotalSeconds<4;}}
        internal int StartDuet(string pose,string words)
        {
            Say(words,pose);poseTimer.Stop();duetPose=pose;
            if(!app.State.ReducedMotion){
                double sign=pose.EndsWith("-a",StringComparison.Ordinal)?1:-1;
                if(pose.StartsWith("echo-bow"))Accent(expressionLean,RotateTransform.AngleProperty,1.55,0,sign*3,sign*2,0);
                else if(pose.StartsWith("echo-"))Accent(gesture,TranslateTransform.XProperty,1.3,0,sign*2.1,sign*1.5,0);
            }
            return activityVersion;
        }
        internal bool InDuet(int version){return IsVisible && !pressed && duetPose!=null && visiblePose==duetPose && version==activityVersion;}
        internal void DuetWords(string words){ShowSpeech(words);}
        internal void FinishDuet(int version)
        {
            if(duetPose!=null && visiblePose==duetPose && version==activityVersion){ResetGesture();DisplayPose(basePose);ShowSpeech(null);}
            duetPose=null;StopDuetStep();
        }
        internal void MakeRoomForDuet(PetWindow other,double imageSpacing)
        {
            Rect left,right;
            if(!TryBounds(out left) || !other.TryBounds(out right))return;
            if(MonitorFromWindow(hwnd,2)!=MonitorFromWindow(other.hwnd,2))return;
            var area=WorkArea(MonitorFromWindow(hwnd,2));
            double imageWidth=(left.Height+right.Height)*.5*(221.0/DesignHeight)*(476.0/512.0);
            double desired=Math.Min(imageWidth*imageSpacing,Math.Max(0,area.Width-Math.Max(left.Width,right.Width)));
            double x=EchoId==0?left.Left:other.EchoId==0?right.Left-desired:(left.Left+right.Left-desired)*.5;
            x=Math.Max(area.Left,Math.Min(area.Right-right.Width-desired,x));
            double y=EchoId==0?left.Top:other.EchoId==0?right.Top:(left.Top+right.Top)*.5;
            y=Math.Max(area.Top,Math.Min(area.Bottom-Math.Max(left.Height,right.Height),y));
            QueueDuetStep(left,new Point(x,y));
            other.QueueDuetStep(right,new Point(x+desired,y));
        }
        internal bool OnLeftOf(PetWindow other,Rect self,Rect target)
        {
            double delta=(target.X+target.Width*.5)-(self.X+self.Width*.5);
            if(Math.Abs(delta)>self.Width*.15 || (EchoId!=0 && other.EchoId!=0))return delta>=0;
            // If both were dropped on the same spot, keep the original pet at its
            // edge and unfold the echo toward the available part of that monitor.
            var primary=EchoId==0?self:target;
            var area=WorkArea(MonitorFromWindow(EchoId==0?hwnd:other.hwnd,2));
            bool primaryOnLeft=area.Right-primary.Right>=primary.Left-area.Left;
            return EchoId==0?primaryOnLeft:!primaryOnLeft;
        }
        void QueueDuetStep(Rect from,Point to)
        {
            if(Math.Abs(from.X-to.X)+Math.Abs(from.Y-to.Y)<2)return;
            duetOrigin=from;duetDestination=to;
            if(app.State.ReducedMotion)MoveDuetStep(1);
            else{StopDuetStep();duetMove.Restart();StartMotionFrames(AnimateDuetStep);}
        }
        void StopDuetStep()
        {
            if(!duetMove.IsRunning)return;
            StopMotionFrames(AnimateDuetStep);duetMove.Reset();
        }
        void AnimateDuetStep()
        {
            if(!duetMove.IsRunning)return;
            if(!IsVisible || pressed || duetPose==null){StopDuetStep();return;}
            MoveDuetStep(Math.Min(1,duetMove.Elapsed.TotalSeconds/.42));
        }
        void MoveDuetStep(double t)
        {
            double blend=t*t*(3-2*t);
            int x=(int)Math.Round(duetOrigin.X+(duetDestination.X-duetOrigin.X)*blend);
            int y=(int)Math.Round(duetOrigin.Y+(duetDestination.Y-duetOrigin.Y)*blend);
            SetWindowPos(hwnd,IntPtr.Zero,x,y,0,0,MoveFlags);
            if(t>=1){StopDuetStep();StoreEchoPosition();}
        }
    }
}
