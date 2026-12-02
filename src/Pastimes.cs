using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed class Pastime
    {
        internal readonly string Key, Title, QLine, MatureLine;
        internal readonly int Shelf;
        internal static readonly string[] Shelves={"案头手作","随身乐坊","掌心花园","旅途拾趣"};
        Pastime(string key,string title,int shelf,string qLine,string matureLine)
        { Key="pastime-"+key; Title=title; Shelf=shelf; QLine=qLine; MatureLine=matureLine; }
        internal static readonly Pastime[] All={
            new Pastime("waxseal","压一枚蜡印",0,"噗，红蜡里长出了一只小龙角！这封信归你。","封口已经冷好了。你看，纹样恰好落在正中。"),
            new Pastime("loom","编织腕绳",0,"把三根线交个朋友，就变成给你的手绳啦。","在绳结里留了些余量，戴着才舒服。"),
            new Pastime("woodprint","拓一页花纹",0,"猜这朵花有几片叶子？纸一掀，答案就出来啦。","纸面吃墨正好，叶脉的浅痕也印下来了。"),
            new Pastime("leather","装订小册",0,"小册子终于有脊梁骨啦，第一页先归你。","线脚收齐了。你想留住的事，可以从这页写起。"),
            new Pastime("brooch","别好胸针",0,"燕子落在我的肩上了！它今天不用扇翅膀。","这枚燕形别针衬你挑的颜色，我很喜欢。"),
            new Pastime("pottery","捏一只陶杯",0,"杯口有点歪？正好，歪这边喝水不会碰龙角！","杯沿我又抹圆了一圈，晾干后留给你挑釉色。"),
            new Pastime("flute","横笛试音",1,"听见没，第一声有点像厨房的水壶！第二声好听啦。","我先吹一个长音。你听尾音散尽，我们再起下一句。"),
            new Pastime("harp","拨响手琴",1,"这一根像雨点，那一根像猫打呼。你选哪根？","琴弦还在轻轻震。让我把这一句的余音留给你。"),
            new Pastime("drum","指尖打鼓",1,"咚，嗒嗒！把我们走路的声音也编进拍子里。","鼓心浑厚，鼓沿清亮。你的拍子我接住了。"),
            new Pastime("castanet","木片合拍",1,"两片小贝壳，偏偏是木头做的，还会唱嗒嗒嗒。","听见那一下轻响了吗？正好落在弱拍上。"),
            new Pastime("sandshell","摇沙听潮",1,"筒子里藏着一场迷你阵雨，我把晴天那头朝上。","从这头到那头，一小把细沙走出了一段潮声。"),
            new Pastime("baton","指挥终拍",1,"看好尾巴，尾巴也想当副指挥呢。收——好！","这一拍请慢慢落下。谢谢你与我一同收住。"),
            new Pastime("bulb","栽下风信子",2,"给它盖个土被子，小尖尖要探出来透气。","根盘朝下，小芽朝光。余下的时日交给它自己。"),
            new Pastime("prune","修一枝薄荷",2,"剪一对叶子，鼻尖就先尝到一口薄荷！","从节上剪下，余下的侧芽便有地方舒展。"),
            new Pastime("terrarium","封存苔景",2,"玻璃罩一扣，桌上多了一座只能用眼睛爬的小山。","把苔纹朝外摆，晨光照来时可以看清它的起伏。"),
            new Pastime("berry","收一篮莓果",2,"数着数着就少了一颗。咳，最大的真的留给你了！","这几颗刚熟。你先选，酸甜各有滋味。"),
            new Pastime("graft","给幼枝系带",2,"系个会呼吸的蝴蝶结，小树也有新腰带啦。","绳圈留得松些。等枝条站稳，我再为它解开。"),
            new Pastime("minttea","舀一勺花蜜",2,"蜜丝拉得好长！像给下午系了一条金色围巾。","让最后一滴自行落下。花蜜入口，也值得慢一点。"),
            new Pastime("spyglass","校准六分仪",3,"一边看地平线，一边偷看你，我能看两个方向啦。","把镜中的星贴近水平线，这一站就有了坐标。"),
            new Pastime("cairn","垒起路标",3,"最高那块我放稳了！路过的小蚂蚁也能找到回程。","扁石放在顶上。下次经过，你我会认得这个转弯。"),
            new Pastime("canteen","分一杯泉水",3,"这只杯子叮的一声，连泉水都像在跟你打招呼！","把杯子握在掌心里吧。走这一段，正好歇脚。"),
            new Pastime("sundial","对准日晷",3,"看，小影子在表盘上挪窝，它走得比我还慢。","将刻度转正。光落在哪里，我们便读到哪里。"),
            new Pastime("kite","牵起纸鸢",3,"线轴别溜掉，风筝在上面，我的小尾巴在下面！","松开半圈线就好。让它顺着这阵风慢慢升高。"),
            new Pastime("fossil","轻刷化石",3,"石头里有个小旋涡！它转了一百万年也没晕。","这道螺纹比我们脚下的小路年长得多，值得细看。")
        };
        internal static readonly Dictionary<string,Pastime> ByKey=All.ToDictionary(p=>p.Key);
        internal static bool Has(string key) {return key!=null && ByKey.ContainsKey(key);}
    }

    public partial class PetState
    {
        public int ActionFrequency=2;
        public List<string> RecentIdleActions=new List<string>();
        internal static readonly string[] ActionRates={"关闭","低","中","高"};
        internal static readonly string[] ActionRateHints={"自主日常动作和三幕演出已关闭，仍可点播。","空闲时约每 2–3 分钟活动一次。","空闲时约每 36–78 秒活动一次。","空闲时约每 18–37 秒活动一次。"};
        internal void NormalizePastimes()
        {
            if(ActionFrequency<0 || ActionFrequency>3)ActionFrequency=2;
            var seen=new HashSet<string>();
            RecentIdleActions=(RecentIdleActions ?? new List<string>()).AsEnumerable().Reverse()
                .Where(k=>!String.IsNullOrWhiteSpace(k) && k.Length<48 && seen.Add(k)).Take(96).Reverse().ToList();
        }
        internal static int IdleSeconds(int frequency,Random random)
        {
            if(frequency==1)return random.Next(120,181);
            if(frequency==3)return random.Next(18,38);
            return random.Next(36,79);
        }
    }

    public sealed partial class Companion
    {
        readonly List<string> recentAmbientScenes=new List<string>();
        // Unheard material has priority. Once a catalog has been heard, draw from
        // the oldest quarter so rare actions stay in circulation as moods change.
        internal static string DrawVaried(IEnumerable<string> pool,List<string> history,Random random,string preferred)
        {
            var keys=pool.Distinct().ToArray();
            var available=keys.Where(k=>!history.Contains(k)).ToArray();
            if(available.Length==0)available=keys.OrderBy(k=>history.IndexOf(k)).Take(Math.Max(1,keys.Length/4)).ToArray();
            string selected=preferred!=null && available.Contains(preferred) && random.Next(3)==0
                ? preferred : available[random.Next(available.Length)];
            history.Remove(selected);history.Add(selected);
            return selected;
        }

        internal string DrawIdleAction()
        {
            var mood=CareMood.From(State);
            var general=DragonVoice.GestureKeys.Where(k=>!DailyAction.ByKey.ContainsKey(k) && k!="rain" && k!="scarf");
            var pool=general.Concat(Pastime.All.Select(item=>item.Key)).Concat(mood.IdlePoses);
            var p=CurrentPlace;
            string favored=mood.IdlePoses[rng.Next(mood.IdlePoses.Length)];
            if(p!=null && p.Report!=null && p.Report.Fresh && !WeatherFailed(p)){
                var weather=DragonVoice.WeatherChoices(p.Report).ToArray();
                pool=pool.Concat(weather);
                if(rng.Next(2)==0)favored=weather[rng.Next(weather.Length)];
            }
            return DrawVaried(pool,State.RecentIdleActions,rng,favored);
        }
        internal bool IdleActionsAllowed {get{return State.ActionFrequency>0 && !State.Quiet && !State.ReducedMotion &&
            !State.Sleeping && FocusStatus=="idle" && !SceneRunning && !EchoEncounterActive && !ArcadeEngaged &&
            alarmNotice==null && (studio==null || !studio.IsKeyboardFocusWithin);}}
    }

    internal sealed partial class PetWindow
    {
        readonly DispatcherTimer pastimeBeat=new DispatcherTimer();
        string pendingPastime;
        bool PlayPastime(string key)
        {
            Pastime action;
            if(!Pastime.ByKey.TryGetValue(key,out action))return false;
            pendingPastime=key;
            // Lead with the hands; let the hem and shoulders settle on the held pose.
            double leanTo=action.Shelf==0?1.2:action.Shelf==1?-1.45:action.Shelf==2?1.8:-.9;
            Accent(expressionLean,RotateTransform.AngleProperty,1.15,0,leanTo*.45,leanTo,0);
            Accent(gesture,TranslateTransform.YProperty,1.12,0,.55,1.2,0);
            pastimeBeat.Stop();
            pastimeBeat.Interval=TimeSpan.FromMilliseconds(1120);
            pastimeBeat.Start();
            return true;
        }
        void FinishPastime(object sender,EventArgs args)
        {
            pastimeBeat.Stop();
            string key=pendingPastime;pendingPastime=null;
            if(key!=visiblePose || key==null || !IsVisible || !poseTimer.IsEnabled || pressed || walking || Flying)return;
            DisplayPose(key+"-end",!app.State.ReducedMotion);
            if(!app.State.ReducedMotion)Accent(gesture,TranslateTransform.YProperty,1.2,0,-.8,-.4,0);
        }
    }
}
