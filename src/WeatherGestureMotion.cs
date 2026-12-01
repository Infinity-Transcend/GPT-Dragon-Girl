using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        internal bool DisplaysWeatherGesture {get {return visiblePose!=null && DailyAction.ByKey.ContainsKey(visiblePose);}}

        private bool PlayWeatherGesture(string key)
        {
            double time, lean, dip;
            switch(key) {
                case "pocketheat": time=2.7;lean=-1.2;dip=1.3; Wisp(119,194,"#E7CBA2",false);break;
                case "breathhands": time=1.9;lean=1.4;dip=1.5; Wisp(143,155,"#D1E2EF",true);break;
                case "earmuffs": time=1.5;lean=-2.8;dip=-.8;break;
                case "waterbottle":time=2.8;lean=1.7;dip=1.5;break;
                case "knitmitts":time=1.9;lean=-1.6;dip=.6;break;
                case "chestnuts":time=2.3;lean=1.6;dip=-1.2;Wisp(146,192,"#E9C7A0",false);break;
                case "snowglove":time=2.4;lean=-1.8;dip=-1;Flake(87,149);break;
                case "snowhare":time=2.8;lean=1.3;dip=2.0;break;
                case "snipflake":time=2.1;lean=-1.8;dip=-1.8;break;
                case "leafroof":time=2.6;lean=1.7;dip=.8;RainDrop(177,143);break;
                case "rainboots":time=1.6;lean=-2.1;dip=-3.3;Ripples(126,294);break;
                case "rainbowl":time=2.2;lean=.9;dip=1.3;RainDrop(133,176);break;
                case "foldfan":time=1.75;lean=-2.4;dip=-.7;Wisp(88,169,"#B9DFDB",true);break;
                case "citrusice":time=2.5;lean=2.2;dip=1.4;break;
                case "sunhat":time=1.7;lean=-1.9;dip=1.0;break;
                case "seedpot":time=2.6;lean=1.7;dip=2.3;break;
                case "leaflens":time=2.2;lean=2.5;dip=1.9;break;
                case "willowring":time=2.6;lean=-1.8;dip=-1.2;break;
                case "pressmaple":time=2.3;lean=1.6;dip=2;break;
                case "acorncup":time=2.25;lean=-2.2;dip=1.4;break;
                case "windfish":time=2;lean=-2.5;dip=-1.1;Wisp(175,150,"#C5DCDD",true);break;
                default:return false;
            }
            Accent(expressionLean,RotateTransform.AngleProperty,time,0,lean*.45,lean,lean*.75,0);
            Accent(gesture,TranslateTransform.YProperty,time,0,dip,dip*.85,0);
            if(key=="knitmitts" || key=="foldfan") Accent(gesture,TranslateTransform.XProperty,time,0,1.5,-1.6,1.3,-.8,0);
            return true;
        }

        private void Fleck(Shape shape,double x,double y,double dx,double dy,double seconds,double delay)
        {
            shape.IsHitTestVisible=false;shape.Opacity=0;
            Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);particles.Children.Add(shape);
            var move=new TranslateTransform();shape.RenderTransform=move;
            var from=TimeSpan.FromSeconds(delay);var duration=TimeSpan.FromSeconds(seconds);
            var ax=new DoubleAnimation(0,dx,duration){BeginTime=from};
            var ay=new DoubleAnimation(0,dy,duration){BeginTime=from};
            move.BeginAnimation(TranslateTransform.XProperty,ax);move.BeginAnimation(TranslateTransform.YProperty,ay);
            var fade=new DoubleAnimationUsingKeyFrames{BeginTime=from,Duration=duration};
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(0)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(.8,KeyTime.FromPercent(.22)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(1)));
            fade.Completed+=delegate{particles.Children.Remove(shape);};
            shape.BeginAnimation(OpacityProperty,fade);
        }
        private void Wisp(double x,double y,string color,bool breeze)
        {
            for(int i=0;i<2;i++) {
                var path=new Path { Data=Geometry.Parse(breeze ? "M0,4 Q5,-1 10,2 T16,0" : "M3,10 C-4,7 9,4 3,0"), Stroke=Solid(color),StrokeThickness=1.35 };
                Fleck(path,x+i*5,y+i*2,breeze ? 13 : 4,breeze ? -5 : -16,.95,.15+i*.38);
            }
        }
        private void RainDrop(double x,double y) {
            for(int i=0;i<2;i++) Fleck(new Ellipse {Width=2.6,Height=4.2,Fill=Solid("#A6DCEC")},x+i*2.5,y,0,12,.65,.2+i*.8);
        }
        private void Flake(double x,double y) {
            var f=new Path {Data=Geometry.Parse("M4,0 V8 M.5,2 L7.5,6 M.5,6 L7.5,2"),Stroke=Solid("#B8DCEC"),StrokeThickness=1};
            Fleck(f,x,y,5,14,1.6,0);
        }
        private void Ripples(double x,double y) {
            for(int i=0;i<2;i++)Fleck(new Ellipse{Width=14+i*6,Height=3+i,Stroke=Solid("#96D3EA"),StrokeThickness=.8},x-i*3,y,0,1,.75,.15+i*.32);
        }
    }
}
