using System;
using System.Windows;

namespace Lunaria
{
    // Velocities are in device-independent pixels per second. A held diagonal
    // keeps its axis until the other axis clearly takes over.
    internal sealed class DragPosture
    {
        internal const string Balance="drag-balance", Brace="drag-brace", FastLeft="drag-fast-left",
            FastRight="drag-fast-right", Lift="drag-lift", Drop="drag-drop", Land="drag-land";
        internal string Pose {get;private set;}
        string candidate;
        double intentTime,poseTime,travel;

        internal DragPosture(){Reset();}
        internal void Reset()
        {
            Pose=candidate=Balance;
            intentTime=travel=0;poseTime=1;
        }
        internal void Move(double dx,double dy){travel+=Math.Sqrt(dx*dx+dy*dy);}
        internal void Step(Point velocity,double elapsed)
        {
            double x=Math.Abs(velocity.X),y=Math.Abs(velocity.Y);
            bool vertical=Pose==Lift || Pose==Drop;
            bool fast=Pose==FastLeft || Pose==FastRight;
            string wanted=travel>=60 ? Brace : Balance;
            double verticalThreshold=vertical ? 24 : travel>=14 ? 40 : 125;
            if(y>verticalThreshold && y>x*(vertical ? .78 : 1.18))
                wanted=velocity.Y<0 ? Lift : Drop;
            else if(x>(fast ? 390 : 610) && x>=y*(fast ? .85 : 1))
                wanted=velocity.X<0 ? FastLeft : FastRight;

            // Give deceleration and reversal time to resolve before folding
            // the wings back into the carried stance.
            double dt=Math.Min(.12,elapsed);
            if(candidate!=wanted){candidate=wanted;intentTime=0;}
            intentTime+=dt;poseTime+=dt;
            double dwell=wanted==Brace || wanted==Balance ? .185 : .065;
            if(wanted==Pose || intentTime<dwell || poseTime<.15)return;
            Pose=wanted;poseTime=0;
        }
    }
}
