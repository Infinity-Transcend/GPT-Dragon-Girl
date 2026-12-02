using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Lunaria
{
    internal sealed class TouchRhythm
    {
        readonly Queue<double> recent=new Queue<double>();
        double lastTap=double.NegativeInfinity, lastDraw=double.NegativeInfinity,lastSpeech=double.NegativeInfinity;
        int displayed=-1;
        internal int Stage {get; private set;}
        internal bool Speak { get; private set; }
        internal bool Register(double seconds,int count)
        {
            while(recent.Count>0 && seconds-recent.Peek()>12)recent.Dequeue();
            for(int i=0;i<count;i++){
                if(recent.Count==12)recent.Dequeue();
                recent.Enqueue(seconds);
            }
            int quick=0;foreach(var time in recent)if(seconds-time<=3)quick++;
            Stage=quick>=4 || recent.Count>=7 ? 2 : recent.Count>=4 || (recent.Count>=2 && (count>1 || seconds-lastTap<=4.5)) ? 1 : 0;
            lastTap=seconds;
            bool change=Stage!=displayed;
            bool draw=change || seconds-lastDraw >= (Stage==2?1.25:.55);
            Speak=draw && (change || seconds-lastSpeech>=4.5);
            if(draw){lastDraw=seconds;displayed=Stage;}
            if(Speak)lastSpeech=seconds;
            return draw;
        }
        internal void Reset(){recent.Clear();displayed=-1;lastTap=lastDraw=lastSpeech=double.NegativeInfinity;}
    }

    // Defer a pair for the user's Windows double-click interval. The third release
    // establishes a rapid petting gesture, and subsequent taps respond without waiting.
    internal sealed class TapRun
    {
        int count; bool rapid;
        internal bool Active {get{return rapid || count>0;}}
        internal int Release()
        {
            if(rapid)return 1;
            if(++count<3)return 0;
            rapid=true;count=0;return 3;
        }
        internal int Finish(){int result=count;count=0;rapid=false;return result;}
    }

    internal sealed partial class DragonVoice
    {
        static readonly string[][] PatPoses={
            new[]{"pat-tuck","pat-horn","pat-palm"},
            new[]{"pat-lock","pat-wing","pat-sleeve"},
            new[]{"pat-ear","pat-tail","pat-timeout"}
        };
        static readonly Dictionary<string,string[]> PatWords=new Dictionary<string,string[]>{
            {"pat-tuck",Lines("这一绺终于乖了。嗯，留在耳后刚刚好。|你手指碰到的那撮，是今早梳了三遍还翘着的。|我把头偏过来一点。好了，两边都整齐啦。|悄悄告诉你，那绺头发很认人。")},
            {"pat-horn",Lines("角尖是凉的，对吧？刚才偷偷贴过窗玻璃。|这里摸起来是不是有一道细纹？是我长高那年留下的。|龙角也收到早安啦，我替它点一下头。|别急，我把尖尖偏过去，手心就碰不到棱了。")},
            {"pat-palm",Lines("轮到我啦，把手借来，轻轻碰个掌。|我也有见面礼。啪，刚好够一颗小星星响一下。|你摸我的头，我给你盖个龙爪印，好不好？|再靠近一点点，就碰到啦。你的手心真暖。")},
            {"pat-lock",Lines("欸，又被你看见了。借这撮银头发挡一下脸。|我躲在发梢后面。你数到三，我就探头。|头发可以藏半边脸，剩下半边笑可藏不住了。|再看我就要把刘海梳到鼻尖啦。")},
            {"pat-wing",Lines("这边翅膀留了一条小缝。嗯，刚好能偷偷看你。|猜猜我藏在哪边。是会轻轻动的那片翅膀哦。|被找到了？我明明把翅尖也收好了。|我躲一下，过会儿再从翅边冒出一只龙角。")},
            {"pat-sleeve",Lines("袖口有点软，我借它藏一下笑。|唔，笑声从袖边漏出来了，你先当作没听见。|手腕都快举酸啦，偏偏还没笑够。|可以继续坐在一起，不过让我先把耳尖的热气散一散。")},
            {"pat-ear",Lines("耳尖要投降啦！这一对先让我护一护。|痒到翅膀都想抖了。我按住耳朵，喘一小口气。|等等，耳朵给自己放半分钟小假。|这里是怕痒区哦。我们先击个掌怎么样？")},
            {"pat-tail",Lines("尾巴借来当一会儿屏风。咦，角尖还露着？|我把脸埋在尾巴里，你猜我的笑窝藏在哪边。|再让我窝一会儿，等脸凉下来就出来。|鳞片有点凉，正好借我降降温。你坐这边陪我。")},
            {"pat-timeout",Lines("暂停一下，小龙要把笑出来的气吸回去。|借半拍给我，我把站歪的脚尖摆正。|我举手休息啦。换我坐着听你说件小事吧。|手先放在这里。我慢慢数三颗星，再和你玩。")}
        };
        internal string TouchPose(int stage,TouchArea area=TouchArea.Any)
        {
            if(!Mature || area==TouchArea.Any) return Vary(PatPoses[stage]);
            return Vary(AreaPoses[(int)area-1][stage]);
        }
        internal string TouchWords(string key,PetState state)
        {
            if(state.MatureForm) return MatureLine(key);
            if(key=="pat-tuck" && state.Energy<30) return "我把头轻轻靠过来。今天这撮头发，就请你帮我别到耳后吧。";
            if(key=="pat-palm" && state.Fullness<25) return "击个掌吧。等会儿我们掰开一块饼，一人一半。";
            return Vary(PatWords[key]);
        }
        static readonly string[] DragBreeze=Lines("呀，起风啦！我把头发收好，你带路。|我的发带跟上啦，尾巴也收好了。|这一段好快，等停下我再把裙摆理平。");
        static readonly string[] DragHome=Lines("站稳啦。这一角的风景，我先替你看看。|我把裙摆压好。好啦，就在这里陪你。|平安靠岸。谢谢你帮我挑个新位置。|鞋尖落好，尾巴也落好。这里可以看见你。");
        internal string DragWords(bool breeze){return Mature ? MatureLine(breeze?"dragBreeze":"dragHome") : Vary(breeze?DragBreeze:DragHome);}
    }

    public sealed partial class Companion
    {
        readonly TouchRhythm touchRhythm=new TouchRhythm();
        readonly Stopwatch touchClock=Stopwatch.StartNew();
        double touchPreviewEnd;
        string lastTouchPose,lastTouchLine;
        internal string TouchPreview {get{return FocusStatus=="idle" && !State.Sleeping && touchClock.Elapsed.TotalSeconds<touchPreviewEnd ? lastTouchPose : null;}}
        internal string TouchPreviewWords {get{return lastTouchLine;}}
        internal string DragWords(bool breeze){return voice.DragWords(breeze);}
        internal void HeadPat(int count,TouchArea area=TouchArea.Any)
        {
            if(State.Sleeping){touchRhythm.Reset();Act("wake");return;}
            if(FocusStatus!="idle"){
                touchRhythm.Reset();lastTouchPose=null;
                if(pet!=null && !State.Quiet && touchClock.Elapsed.TotalSeconds>=touchPreviewEnd)
                    pet.Say(State.MatureForm ? voice.MatureLine("touchFocus") : "摸头收到了。我把书签压好，陪你接着专注。","focus");
                touchPreviewEnd=touchClock.Elapsed.TotalSeconds+4.5;return;
            }
            InterruptScene();
            double now=touchClock.Elapsed.TotalSeconds;
            bool redraw=touchRhythm.Register(now,count);
            int bond=PetState.Meter(State.Bond+count);
            if(bond!=State.Bond){State.Bond=bond;Save();}
            if(!redraw)return;
            lastTouchPose=voice.TouchPose(touchRhythm.Stage,area);
            lastTouchLine=voice.TouchWords(lastTouchPose,State);
            touchPreviewEnd=now+5;
            if(pet!=null)pet.ContactPose(lastTouchPose,touchRhythm.Speak?lastTouchLine:null,true);
        }
    }
}
