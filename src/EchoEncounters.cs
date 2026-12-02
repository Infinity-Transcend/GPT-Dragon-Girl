using System;
using System.Collections.Generic;
using System.Windows;

namespace Lunaria
{
    internal sealed class EchoDuet
    {
        internal readonly string Title, LeftPose, RightPose, LeftWords, RightWords;
        internal readonly double ImageCenterSpacing;
        readonly string matureCall,matureAnswer;
        EchoDuet(string title,double spacing,string left,string right,string call,string answer,string fullCall,string fullAnswer)
        { Title=title;ImageCenterSpacing=spacing;LeftPose=left;RightPose=right;LeftWords=call;RightWords=answer;matureCall=fullCall;matureAnswer=fullAnswer; }
        internal string Greeting(bool mature){return mature?matureCall:LeftWords;}
        internal string Reply(bool mature){return mature?matureAnswer:RightWords;}

        internal static readonly EchoDuet[] All={
            new EchoDuet("掌心暗号",168/235.0,"echo-palm-a","echo-palm-b","说好啦，碰一下掌就算找到彼此。","啪！认出你啦，连小指头都对上了。","把手给我。方才人群里，我就是这样认出你的。","掌心还带着茶盏的暖意。你果然先到了。"),
            new EchoDuet("一颗纸星",172/235.0,"echo-star-a","echo-star-b","这颗星星折得有点歪，还是想送给你。","两只手接好啦。歪的那一角，我最喜欢。","折了颗纸星给你。拆开最后一道褶，里面有字。","原来是今日的日期。那我便收进这一页。"),
            new EchoDuet("借半边翅",136/235.0,"echo-wing-a","echo-wing-b","这里有点风，往我翅膀底下靠一靠？","嗯，刚好。你听，外面的风声变小了。","近些吧。我这一侧的翅膀正好能遮风。","那我替你托着袖口。我们慢慢过去。"),
            new EchoDuet("袖边回礼",173/235.0,"echo-bow-a","echo-bow-b","这位和我长得很像的小姐，下午茶有空吗？","收到你的邀请。茶杯归我，点心归你。","茶汤刚好。可赏脸与我坐一盏茶的工夫？","乐意之至。我带了两块桂花糕，恰好对分。"),
            new EchoDuet("双人合拍",.88,"violin","bell","我拉短短的一句，你来接最后一拍？","叮。我们刚好一起停在这里。","我奏前两句。听见我收弓，你便轻轻落铃。","听见了。留这一缕余响，让窗外的风接下去。"),
            new EchoDuet("桌角邮差",.88,"write","letter","这封信只要送到三步远，要贴邮票吗？","我收到啦。邮资就收一个笑窝好了。","一封近得不用邮票的信，还请你亲自拆。","原来是约我明日看花。回信就在这里：我会来。")
        };
    }

    internal sealed class EchoContact
    {
        bool touching,played;
        double separatedSince=double.NaN, nextTime;
        // Only the painted middle/lower part of the transparent window is a character.
        // The upper 27% accommodates its speech bubble and must not count as a touch.
        internal static double BodyDistance(Rect a,Rect b)
        {
            double cx=(a.Left+a.Width*.5)-(b.Left+b.Width*.5);
            double cy=(a.Top+a.Height*.63)-(b.Top+b.Height*.63);
            double rx=Math.Max(1,(a.Width+b.Width)*.295);
            double ry=Math.Max(1,(a.Height+b.Height)*.23);
            return cx*cx/(rx*rx)+cy*cy/(ry*ry);
        }
        internal bool Observe(Rect a,Rect b,double seconds,bool available)
        {
            double distance=BodyDistance(a,b);
            if(distance>1.4) {
                if(double.IsNaN(separatedSince))separatedSince=seconds;
                if(seconds-separatedSince>=.55){touching=false;played=false;}
                return false;
            }
            separatedSince=double.NaN;
            if(distance<=1)touching=true;
            if(!touching || played || distance>1 || !available || seconds<nextTime)return false;
            played=true;nextTime=seconds+18;return true;
        }
    }

    internal sealed class EchoDeck
    {
        readonly Queue<EchoDuet> deck=new Queue<EchoDuet>();
        EchoDuet previous;
        internal static int Affinity(int a,int b)
        {
            int lo=Math.Min(a,b),hi=Math.Max(a,b);
            if(lo==0)return hi==1?4:hi==2?1:2;
            if(lo==1)return hi==2?5:0;
            return 3;
        }
        internal EchoDuet Draw(Random rng,int preferred=-1)
        {
            if(deck.Count==0) {
                var options=(EchoDuet[])EchoDuet.All.Clone();
                for(int i=options.Length-1;i>0;i--){
                    int j=rng.Next(i+1);var swap=options[i];options[i]=options[j];options[j]=swap;
                }
                if(options[0]==previous){options[0]=options[1];options[1]=previous;}
                foreach(var item in options)deck.Enqueue(item);
            }
            // Each pair has a favourite greeting. It gets a chance to move forward
            // within this shuffle, so favourites still leave space for every other scene.
            if(preferred>=0 && rng.Next(3)!=0){
                var favourite=EchoDuet.All[preferred];
                if(favourite!=previous && deck.Contains(favourite))
                    while(deck.Peek()!=favourite)deck.Enqueue(deck.Dequeue());
            }
            return previous=deck.Dequeue();
        }
    }
}
