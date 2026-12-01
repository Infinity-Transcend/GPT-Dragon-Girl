using System;

namespace Lunaria
{
    internal sealed class Stroll
    {
        internal readonly string Key, Title, Line, Body;
        internal readonly double Stride, Period, Lift, Rock, Sway;
        private Stroll(string key,string title,string line,double stride,double period,double lift,double rock,double sway)
        {
            Key=key; Title=title; Line=line; Stride=stride; Period=period; Lift=lift; Rock=rock; Sway=sway;
            Body=key=="walk-0" ? "walk-body" : key+"-body";
        }
        internal static readonly Stroll Plain=new Stroll("walk-0","立即散步","迈开步子，去桌面的另一边看看。",WalkCycle.Stride,WalkCycle.Period,WalkCycle.Clearance,1,1);
        internal static readonly Stroll Lantern=new Stroll("walk-lantern","提灯夜巡","我把灯挑高一些。看，下一小步要踩的地方已经亮了。",39,2.02,1.85,.62,.57);
        internal static readonly Stroll Flowers=new Stroll("walk-posy","携花缓行","把脚步放轻一点。花篮里那朵橘色的，还沾着露水呢。",42,1.89,2.1,.7,.55);
        internal static readonly Stroll Letters=new Stroll("walk-mail","踏步送信","这一封贴了亮晶晶的邮票，想赶在茶还热时送到你手里。",51,1.47,2.9,.94,.87);
        internal static readonly Stroll[] All={Plain,Lantern,Flowers,Letters};
        internal static Stroll Find(string key) {return Array.Find(All,s=>s.Key==key);}
    }

    public partial class PetState
    {
        public int RoamFrequency=1;
        internal static readonly string[] RoamLabels={"慢","中","高"};
        internal static string RoamHint(int level)
        {
            switch(level) {
                case 0:return "桌面空闲时，每 3–5 分钟出发一次";
                case 2:return "桌面空闲时，每 30–60 秒出发一次";
                default:return "桌面空闲时，每 75–150 秒出发一次";
            }
        }
        internal int NextRoamDelay(Random random)
        {
            switch (RoamFrequency) {
                case 0:return random.Next(180,301);
                case 2:return random.Next(30,61);
                default:return random.Next(75,151);
            }
        }
    }
}
