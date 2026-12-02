using System;
using System.Collections.Generic;
using System.Linq;

namespace Lunaria
{
    public partial class PetState
    {
        public List<string> RecentWeatherGestures = new List<string>();
        internal void NormalizeGestureHistory()
        {
            if (RecentWeatherGestures==null) RecentWeatherGestures=new List<string>();
            var seen=new HashSet<string>();
            RecentWeatherGestures=RecentWeatherGestures.AsEnumerable().Reverse()
                .Where(k=>k!=null && Array.IndexOf(DragonVoice.GestureKeys,k)>=0 && seen.Add(k)).Take(48).Reverse().ToList();
        }
    }
    internal sealed class DailyAction
    {
        internal readonly string Key, Title;
        internal readonly string[] Aliases, Words;
        private DailyAction(string key, string title, string aliases, string lines)
        {
            Key=key; Title=title; Aliases=aliases.Split('|'); Words=lines.Split('|');
        }

        internal static readonly DailyAction[] All = {
            new DailyAction("pocketheat", "捧起手炉", "捂手炉|暖暖手", "蓝瓷手炉刚好盛得下两只掌心。你先捂一会儿。|我把手炉转了半圈，最暖的那面朝你。|这只手炉有个小缺口，我摸一下就知道哪边是正面。|手心慢慢暖起来的时候，我总想把今天也过慢一点。"),
            new DailyAction("breathhands", "掌心呵气", "呵口气|搓搓手", "呼——白白的一小团，从我的指缝逃走了。|先把手指一根根收进掌心，再轻轻呵一口。你也来？|我的手捂暖啦。来，隔着袖子和你碰一下拳。|我往手心吹了个看不见的圆，再把它慢慢揉开。"),
            new DailyAction("earmuffs", "扶正耳罩", "戴耳罩|捂捂耳朵", "把耳罩往上推一点。好啦，现在风也只能和我小声说话。|左耳暖了，右耳还探在外面偷听呢。|你的那边要留条缝听车声，我的这边留着听你。|两团软绒刚好卡在龙角下面，我晃晃脑袋给你看。"),
            new DailyAction("waterbottle", "抱热水袋", "抱热水袋|抱个暖水袋", "抱住这只热水袋，肚子前面就多了一小块晴天。|布套是我织的，右下角多织了一颗歪歪的小星。|我把水袋挪到臂弯里了，要把最暖的地方留给你。|你瞧，水袋轻轻一晃，我怀里像藏了一阵小潮汐。"),
            new DailyAction("knitmitts", "织一只手套", "织手套|织个手套", "拇指这儿多留了一针，你弯手指时会舒服些。|一针给今天，一针给明天。第三针？留给你挑颜色。|哎，尾巴压住毛线了。等我把它请开再织一行。|这只手套才织到半截，试戴的名额我先留给你。"),
            new DailyAction("chestnuts", "剥糖炒栗子", "剥栗子|分我一颗栗子", "纸袋里有颗圆滚滚的栗子，我给你剥成一整颗。|栗子壳啪地响了一下，像柴火里跳出的小音符。|剥好的这颗金灿灿的，吹一吹再递给你。|纸袋两边都挺暖。你握这头，我就握另一头。"),
            new DailyAction("snowglove", "手套接雪花", "接片雪花|接雪花", "雪花落在深色手套上，六个角一下就数清了。|别急着碰，让它在毛线尖上再坐两秒。|我把手背斜给你看，白白的小花刚好开在中间。|一眨眼变成水珠啦。你记轮廓，我记它落下来的路。"),
            new DailyAction("snowhare", "捏一只雪兔", "捏雪兔|堆雪兔", "两片叶耳朵插好。小雪兔面朝你，算它先打招呼。|左耳短一些它也挺神气，我给它轻轻拍了拍背。|这只雪兔的鼻尖有点歪，和我捏它时的表情一样。|给它留一条脚印吧，明早就像它自己出过门。"),
            new DailyAction("snipflake", "展开纸雪花", "剪窗花|剪雪花", "打开最后一道折痕……呀，我们剪出了六扇小窗。|把这片纸雪花举到光下，桌上就落下一圈花影。|剪刀已经放好了。来，你牵住纸尖，我们一起展开。|多出来的那个小角我很喜欢，谁说雪花得一模一样？"),
            new DailyAction("leafroof", "荷叶听雨", "听荷叶雨|举荷叶", "我把叶柄偏向你，叶面上这一阵小鼓点就听得更清了。|一滴水沿着叶脉跑，到了尖尖才肯跳下去。|我们躲在荷叶边上，猜下一颗雨点会落在哪。|叶伞有点小，好在听雨只用把耳朵伸过来。"),
            new DailyAction("rainboots", "踮脚试雨靴", "试雨靴|踩踩水", "这只黄雨靴轻碰一下水面，圆圈就追着圆圈跑。|我先试试深浅，你帮我看住这条爱凑近的尾巴。|把脚尖抬起来，靴边最后一滴水才舍得走。|我走一小步，你猜水里的那片云会碎成几片？"),
            new DailyAction("rainbowl", "瓷碗接雨", "接一碗雨|听雨滴", "小瓷碗开场。嗒，然后是叮，雨点比我更会即兴。|碗里的两圈水纹碰头了，又安安静静穿过去。|我捧稳这只碗，你来猜哪一滴会落在正中。|等雨停，把这碗水送给窗边的小花吧。"),
            new DailyAction("foldfan", "折扇送凉", "扇扇风|给我扇风", "扇面打开，是一片青绿的山。我把山风分你一点。|我慢慢扇，你桌上的书签就不会被吹跑。|给你两下，再给我一下。这本账我算得很情愿。|这阵风要是能折进扇骨里，我就给你留到午后。"),
            new DailyAction("citrusice", "倒一杯橘子水", "倒橘子水|来杯冰饮", "橘子片转到杯沿了。我扶着杯子，你挑一块冰。|先倒半杯，冰块碰出的小音符正好听得清。|这杯给你，我的那杯要多藏一片橘子。|水面慢慢盖过果皮，杯底也变成了小小的夕阳。"),
            new DailyAction("sunhat", "压住草帽", "戴草帽|扶扶帽檐", "草帽从两只角中间戴稳啦。要借你这半边阴凉吗？|我把蓝丝带打了个活结，风来时它还能跳一小段。|压低一点帽檐，外面亮亮的世界就有了柔软的边。|帽子戴好了。你要是找我，认那根飘起来的蓝带子。"),
            new DailyAction("seedpot", "春泥点种", "种一粒种子|播种", "种子睡稳了，我拿指尖给它盖一小层土。|在盆沿画个记号吧。它发芽的那天，我们还能认出是哪一颗。|我挖了个刚好的小窝，多一分嫌深，少一分怕晒。|给这盆新住客留扇小窗吧，我想和你一起等它冒头。"),
            new DailyAction("leaflens", "放大镜看新叶", "看叶脉|看看新芽", "往镜片这边一点，叶脉原来有这么多条小岔路。|我从叶柄一路找过来，最细的那一条像你写的小逗号。|一片叶子也有整张地图。今天想从哪条路走？|先别摘，让它好好长在枝上，我们凑近看看就好。"),
            new DailyAction("willowring", "编一圈柳环", "编柳环|编个花环", "我把柳枝绕成一个圈，多出来的芽尖正好当小别针。|这个柳环只差最后一搭。你扶住，我来收尾。|圆得不太规整，恰好能给小风留个出口。|枝条弯下来的时候得慢，我的尾巴也跟着弯成了一圈。"),
            new DailyAction("pressmaple", "夹一片枫叶", "压枫叶|做叶子书签", "枫叶就夹在这里，以后翻到这一页，秋天会先探出头。|让叶柄伸出来一点。你看，它已经很像一枚书签了。|红的这面朝你，翻过来还有一行细细的叶脉。|我把书合得特别轻，怕把这一页的秋天吵醒。"),
            new DailyAction("acorncup", "数一篮橡果", "数橡果|挑橡果", "一颗戴帽子，一颗帽子掉了。你猜它俩是兄弟吗？|篮子里这颗最小，却戴着最大的一顶帽子。|我把圆的往左挪，尖的往右挪。中间那颗归你决定。|把篮子轻轻放下，听，橡果们替我们鼓了次掌。"),
            new DailyAction("windfish", "放飞风向鱼", "放风向鱼|看看风向", "风一来，小鱼肚子就鼓了起来。它不用水也会游。|我握住短柄，你瞧鱼尾正悄悄往哪边指。|风停了一下，小鱼也歇一口气。我俩都挺懂它。|今天的风把鱼鳍吹得好精神，像刚听见你叫它。")
        };
        internal static readonly Dictionary<string,DailyAction> ByKey = All.ToDictionary(a=>a.Key);
        internal sealed class Shelf {
            internal readonly string Name;
            internal readonly DailyAction[] Actions;
            internal Shelf(string name, int first, int count) { Name=name; Actions=All.Skip(first).Take(count).ToArray(); }
        }
        internal static readonly Shelf[] Shelves = {
            new Shelf("寒日暖身",0,6), new Shelf("听雨看雪",6,6), new Shelf("夏日纳凉",12,3),
            new Shelf("春芽秋实",15,6)
        };
        internal static string Requested(string command)
        {
            var item=Array.Find(All,a=>a.Title==command || Array.IndexOf(a.Aliases,command)>=0);
            return item==null ? null : item.Key;
        }
    }

    internal sealed partial class DragonVoice
    {
        private static readonly string[][] SkyActions = {
            Lines("leafroof|rainboots|rainbowl|rain"),
            Lines("snowglove|snowhare|snipflake|earmuffs|waterbottle|knitmitts"),
            Lines("rainbowl|knitmitts|snipflake|tea|write"),
            Lines("lantern|tea|snipflake|map|write"),
            Lines("foldfan|citrusice|sunhat|water|picnic"),
            Lines("pocketheat|breathhands|earmuffs|waterbottle|knitmitts|chestnuts|scarf|tea"),
            Lines("sunhat|windfish|leaflens|map|sketch"),
            Lines("windfish|leaflens|sketch|origami|write"),
            Lines("lantern|telescope|star|letter|tea")
        };
        private static readonly string[][] SeasonActions = {
            Lines("seedpot|leaflens|willowring|flower|water"),
            Lines("foldfan|citrusice|sunhat|leafroof|water|picnic"),
            Lines("pressmaple|acorncup|chestnuts|windfish|sketch"),
            Lines("pocketheat|earmuffs|waterbottle|knitmitts|snipflake|breathhands|chestnuts")
        };
        private readonly Dictionary<string,long> lastGestureUse = new Dictionary<string,long>();
        private readonly List<string> savedGestureOrder;
        private long gestureTurn;
        internal DragonVoice(Random random,List<string> remembered,PetState activeState=null) : this(random)
        {
            this.activeState=activeState;
            savedGestureOrder=remembered;
            if(remembered!=null) foreach(var key in remembered) lastGestureUse[key]=++gestureTurn;
        }

        // Least recently used first, with random tie breaking. Weather cards, ambient hellos,
        // and seasonal hellos share the history so alternating entry points also rotates poses.
        private string RotateGesture(IEnumerable<string> keys)
        {
            var pool=keys.Distinct().Select(key=>{
                long turn; lastGestureUse.TryGetValue(key,out turn);
                return new { Key=key, Turn=turn };
            }).ToArray();
            long oldest=pool.Min(p=>p.Turn);
            var candidates=pool.Where(p=>p.Turn==oldest).ToArray();
            string next=candidates[random.Next(candidates.Length)].Key;
            lastGestureUse[next]=++gestureTurn;
            if(savedGestureOrder!=null) {savedGestureOrder.Remove(next); savedGestureOrder.Add(next);}
            return next;
        }

        internal static IEnumerable<string> WeatherChoices(WeatherReport report)
        {
            int group=WeatherGroup(report);
            IEnumerable<string> pool=SkyActions[group];
            if ((group==0 || group==3 || group==7) && report.Feels<=9)
                pool=pool.Concat(new[]{"pocketheat","earmuffs","waterbottle"});
            if (report.Wind>=20 && group!=2) pool=pool.Concat(new[]{"windfish"});
            return pool;
        }

        internal string WeatherGesture(WeatherReport report) { return RotateGesture(WeatherChoices(report)); }

        internal string SeasonGesture(int season) { return RotateGesture(SeasonActions[season]); }

        internal string WeatherActionLine(WeatherReport report,string key)
        {
            return Vary((Mature ? QuietSkies : Skies)[WeatherGroup(report)])+Line(key);
        }
    }
}
