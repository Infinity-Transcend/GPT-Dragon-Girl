using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        readonly TapRun tapRun=new TapRun();
        NativePoint lastRelease;
        readonly Stopwatch dragClock=new Stopwatch();
        bool dragReaction,gaveDragLine;
        DateTime nextDragWords;
        bool PointerPosition(MouseEventArgs e,out NativePoint point)
        {
            if(GetCursorPos(out point))return true;
            if(PresentationSource.FromVisual(this)==null)return false;
            var screen=PointToScreen(e.GetPosition(this));
            point.X=(int)Math.Round(screen.X);point.Y=(int)Math.Round(screen.Y);
            return true;
        }

        void FinishTapRun()
        {
            pendingClick.Stop();
            int count=tapRun.Finish();
            if(count==2)app.OpenPanel("home");
            else if(count==1)PatHere(1);
        }
        void CancelTapRun(){pendingClick.Stop();tapRun.Finish();}
        void CancelHeldPointer()
        {
            if(!pressed)return;
            pressed=false;CancelTapRun();
            if(dragged)FinishDragPlacement();
        }
        void QueueTapRelease()
        {
            lastRelease=pressedAt;
            int pats=tapRun.Release();
            if(pats>0)PatHere(pats);
            pendingClick.Stop();pendingClick.Interval=TimeSpan.FromMilliseconds(GetDoubleClickTime());pendingClick.Start();
        }

        internal void ContactPose(string pose,string words,bool temporary)
        {
            if(pose.StartsWith("pat-",StringComparison.Ordinal))Touch();
            balloon.IsHitTestVisible=false;balloon.ToolTip=null;balloon.Cursor=null;
            poseTimer.Stop();ResetGesture();DisplayPose(pose);
            if(!app.State.ReducedMotion && IsVisible)AnimateContact(pose);
            if(temporary){poseTimer.Interval=TimeSpan.FromSeconds(pose=="drag-land"?3:5);poseTimer.Start();}
            ShowSpeech(words);
        }

        void AnimateContact(string pose)
        {
            switch(pose){
                case "pat-tuck": Accent(expressionLean,RotateTransform.AngleProperty,1.1,0,-1.1,-.7,0);break;
                case "pat-horn": Accent(gesture,TranslateTransform.YProperty,.9,0,1.2,.4,0);break;
                case "pat-palm": Accent(gesture,TranslateTransform.XProperty,.8,0,1.8,1,0);break;
                case "pat-lock": Accent(expressionLean,RotateTransform.AngleProperty,1.4,0,1.3,.9,0);break;
                case "pat-wing": Accent(gesture,TranslateTransform.XProperty,1.2,0,-1.5,.7,0);break;
                case "pat-sleeve": Accent(expressionScale,ScaleTransform.ScaleYProperty,1.1,1,.994,1.002,1);break;
                case "pat-ear": Accent(expressionLean,RotateTransform.AngleProperty,.9,0,-1.4,.5,0);break;
                case "pat-tail": Accent(gesture,TranslateTransform.YProperty,1.6,0,2.4,1.1,0);break;
                case "pat-timeout": Accent(expressionScale,ScaleTransform.ScaleYProperty,1.3,1,.991,1);break;
                case "drag-balance": Accent(expressionLean,RotateTransform.AngleProperty,.85,0,1.6,-.7,0);break;
                case "drag-brace": Accent(expressionLean,RotateTransform.AngleProperty,1,0,-1.7,-.4,0);break;
                case "drag-land": Accent(gesture,TranslateTransform.YProperty,.8,-1.2,1.1,.4,0);break;
            }
        }

        bool CanReactToDrag(){return basePose=="idle" && app.FocusStatus=="idle" && !app.State.Sleeping;}
        void StartDragFeedback(NativePoint mouse)
        {
            dragReaction=CanReactToDrag();gaveDragLine=false;
            dragClock.Restart();
            BeginDrape();
            if(dragReaction)ContactPose("drag-balance",null,false);
            MoveDrape(mouse);
        }
        string DragLine(bool breeze)
        {
            if(app.State.Quiet || DateTime.UtcNow<nextDragWords || dragClock.Elapsed.TotalSeconds>=20)return null;
            nextDragWords=DateTime.UtcNow.AddSeconds(20);
            return app.DragWords(breeze);
        }
        void FinishDragFeedback()
        {
            droppedAt=DateTime.UtcNow;
            if(dragReaction && CanReactToDrag()){
                ContactPose("drag-land",gaveDragLine?null:DragLine(false),true);
            }
            dragClock.Stop();dragReaction=false;
        }
    }
}
