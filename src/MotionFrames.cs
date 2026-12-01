using System;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        Action motionFrame;
        readonly Stopwatch sinceMotionFrame=new Stopwatch();
        readonly DispatcherTimer motionFallback=new DispatcherTimer(DispatcherPriority.Render);
        TimeSpan lastPresentation;

        void StartMotionFrames(Action frame)
        {
            bool first=motionFrame==null;
            motionFrame+=frame;
            if(!first)return;
            lastPresentation=TimeSpan.MinValue;
            sinceMotionFrame.Restart();
            CompositionTarget.Rendering+=OnMotionPresentation;
            motionFallback.Interval=TimeSpan.FromMilliseconds(32);
            motionFallback.Tick+=OnMotionFallback;
            motionFallback.Start();
        }
        void StopMotionFrames(Action frame)
        {
            motionFrame-=frame;
            if(motionFrame!=null)return;
            motionFallback.Stop();
            motionFallback.Tick-=OnMotionFallback;
            CompositionTarget.Rendering-=OnMotionPresentation;
            sinceMotionFrame.Reset();
        }
        void OnMotionPresentation(object sender,EventArgs args)
        {
            var time=((RenderingEventArgs)args).RenderingTime;
            if(lastPresentation==time)return;
            lastPresentation=time;
            TickMotionFrames(4);
        }
        void OnMotionFallback(object sender,EventArgs args)
        {
            // Background/remote desktops may stop delivering presentation callbacks.
            // A normally presented window already advanced within the last frame.
            TickMotionFrames(25);
        }
        void TickMotionFrames(int minimumMilliseconds)
        {
            var step=motionFrame;
            if(step==null || sinceMotionFrame.ElapsedMilliseconds<minimumMilliseconds)return;
            sinceMotionFrame.Restart();
            step();
        }
    }
}
