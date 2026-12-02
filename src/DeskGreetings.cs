using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Lunaria
{
    public partial class PetState { public bool ProactiveHello = true; }

    internal sealed partial class DragonVoice
    {
        static readonly string[][] Seasons = {
            Lines("春天见。|春天的白昼在慢慢变长。|春风从窗边经过啦。|春日见面礼，给你。|一想到春天，我的尾巴就有点闲不住。|今天想和你给春天留个纪念。|春天的颜色要慢慢看。|你好呀，又是一年春。"),
            Lines("夏天见。|夏天的白昼好长呀。|我很喜欢夏天傍晚的风。|借一点夏天给你。|今夏又能和你一起过啦。|夏日小摊今天也开门。|夏天的故事可以讲慢一点。|想跟你一起偷个夏日的闲。"),
            Lines("秋天见。|我在等今年的第一阵桂花香。|一进秋天，我就惦记起金黄的颜色。|秋日问候送到。|秋风一来，袖口也跟着轻轻动。|今天想和你收一点秋意。|秋天好，桌边还有你的位置。|陪你慢慢过这个秋天。"),
            Lines("冬天见。|冬日的太阳光总让我想坐近一点。|留一小段冬日时光给你。|天短了，见你这会儿可要珍惜。|又是一年冬，好高兴你在。|冬天的声音好像都轻了一点。|冬日里跟你打声招呼。|冬天见，靠近一点也好。")
        };
        static readonly string[][] Skies = {
            Lines("雨点敲起小鼓。|听，雨声有轻有重。|今天的窗外要慢慢听。|雨天里见到你了。|雨声刚好能给我们打拍子。|聊一小会儿雨天吧。|这声问候送到你这边。"),
            Lines("雪天见。|看雪时，脚步也可以放慢。|窗外的声音好像轻了。|今天的天气卡要留一点白。|雪落下来的样子真值得慢慢看。|雪天也想来跟你打声招呼。"),
            Lines("听见雷声的话，就先在屋里歇会儿。|我们等这阵雷雨过去。|雷雨的乐谱有点响。|雷阵雨天，我就在这儿陪你。|今天先从屋里看天空。|这样的天气，适合待在一起。"),
            Lines("雾给远处留了空白。|雾天见，路上慢一点。|看不远的时候，先看眼前。|雾天的轮廓格外柔和。|我在这边，你靠近一点。|等雾散些再走也来得及。"),
            Lines("体感有点热。|今天找个阴凉的桌角吧。|天热就慢慢来。|出门的时候，记得在凉快处歇歇。|这股热意还真有存在感。|炎热天气里，想给你一点清凉。"),
            Lines("体感偏凉。|这个温度，手指容易先觉得冷。|出门记得把衣领拢好。|天气凉，坐近一点吧。|看到这个温度就想来看看你。|冷天的问候要暖一点。"),
            Lines("晴天见。|今天的天光真适合看颜色。|天气卡上放晴啦。|要是想出去走走，我也想跟上。|晴天的问候送到。|这份晴朗，分一点给你。"),
            Lines("云的轮廓很适合猜谜。|云天的光线真柔和。|天空的灰也有好多种。|天气卡收好啦。|天上的云也挺爱结伴。|这会儿可以慢慢看云。"),
            Lines("夜色这页归我们啦。|晚一点的问候，轻轻说给你听。|夜里来打声招呼。|窗外的天色沉下去了。|夜里有你作伴真好。|我们慢慢过这一小段夜色。")
        };
        static readonly string[] WelcomeBack = Lines("回来啦，书签还在那一页。|又见面啦，给你挪个位置。|你回来得正好，我刚把茶杯放稳。|欢迎回来，尾巴先替我挥了挥。|回来啦。我从书后面偷偷看见你了。|我给你留了一块星星饼，最大的那个角还在。|又坐到一起啦，这会儿想轻松一点吗？|桌角的小灯还亮着，欢迎回来。|欢迎回来，蛙王在我袖子里排练了三遍问好。|咦，是你！我们下次接着折那只纸风车呀。|回来得巧，我刚给这一页编好一个结尾。|你的杯垫在这边，碰一碰算我们的小小碰杯。|看见你了。给你留的那格漫画，还差最后一个表情。|刚才把两支笔摆成了一对龙角。来，看看像不像我。|又见面啦。我学会用尾尖翻书了，等会儿给你演一次。|回来了就坐近些，这段小曲只差一个人听。");
        static readonly string[] MonthNotes = Lines("我把今天的书签放好啦。|这个月的手帐还空着好几行，要一起画吗？|我把问候写在这一页的页边了。|新的一笔交给你，想画星星还是画朵花？");
        internal static int SeasonOf(int month, double latitude) {
            int season = ((month + 9) % 12) / 3;
            return latitude < 0 ? (season+2)%4 : season;
        }

        static readonly string[][] ClockLines = {
            Lines("夜深了，我把声音放小一点。你想安静坐着也好。|这会儿见面像在纸页背面传字条，我先写一个好看的「嗨」。|小夜班的灯还亮着。要翻书的话，我帮你守住这一页。|这么晚的问候适合用铅笔，轻轻一笔就到你手边。|夜半好。我在练习不出声地鞠躬，尾巴差点先睡着。|夜里相遇，就让这只小纸船载一句轻声的你好吧。"),
            Lines("早呀。我给今天画了一个圆滚滚的开头。|早上好。两种书签你挑一种，另一种我留着。|今早我把发结系反了，照镜子才发现。跟你打招呼倒是很熟练。|早安，第一句问好还热乎，我双手递给你。|早上见。我的纸风车还缺第一口风，想来试试吗？|新的一天见面啦。给你留的那张小椅子，在龙尾旁边。"),
            Lines("中午好，今日菜单上有一道叫「坐下来聊三句」的小菜。|午间来串门。捏个小饭团的话，你会给它加哪种馅？|日历翻到中午了，我给这段留白画一只正在晒肚皮的猫。|午安。我的茶杯有两只耳朵，你猜是兔子还是我的龙角？|中午见。先和我把这块想象中的蛋卷一人分一半吧。|正午的问候送到。我学青蛙说了声「呱」，自己先笑了。"),
            Lines("下午好，正是翻到故事第二章的时候。|午后的新发现：缎带绕两圈，第三圈就有自己的主意。|下午茶桌边有个空杯，你喜欢用大的还是小的？|下午见！如果把这会儿画成一幅画，我想先给你画把靠背椅。|午后我在调紫色，颜色差一点点。你坐近看看？|我有一张下午专用的书签，背面画的是偷吃点心的龙。"),
            Lines("晚上好。把今日最喜欢的一小段写给我听，好吗？|到了晚间场，蛙王的王冠总算戴正了。要看手偶戏吗？|晚间好。我在谱纸边上画了一碟饼干，越画越饿。|晚上的第一句问候，借你的杯沿轻轻碰一下。|晚上见。今天的故事可以随便从哪一页讲起。|今晚我的缎带舞排好了，最后那一圈特意留得很圆。"),
            Lines("晚安前见一面。来，把今天夹进书签里。|夜已经很深了，我陪你把句号写得慢一点。|这会儿适合讲一个很小的故事，小到正好捧在手里。|夜深好。我的笔帽盖上了，要听你说两句也随时可以。|晚一点的问好来啦。枕头最软的那个角给你。|深夜的龙尾有点懒，我让尾巴尖代替我挥挥手。")
        };
        static readonly string[][] WeekLines = {
            Lines("周日好，今天这一页我想画宽一点，多留几块空白。|星期天遇见你啦。纸风车转几圈才算一小趟旅行？|周日的明信片上留着一个位置，你想贴哪枚邮票？|星期日见。我给蛙王排了一场只有一位观众的小戏。"),
            Lines("星期一好。新一周的书签，我给你折了个不硌手的角。|周一这一页还是新的，第一笔要不要一起画？|又走到一周的开头了。你挑支笔，我挑张纸。|周一见。今天就从一句普通的你好开始，也很好。"),
            Lines("周二见！我的月历上，星期二旁边画着两个小铃铛。|星期二的小约定，轮到我先跟你挥一下手。|周二好。我想给今天的书签缝颗小扣子，颜色让你挑。|星期二这页收到一枚叶子，我在叶脉旁边写了你的座位号。"),
            Lines("周三好。我把一周的中间折成书脊，刚好能在这里靠一靠。|星期三见。今天夹在月历里的，是一张画着拱桥的小纸条。|周三的手偶戏排练中，蛙王说它的王冠有点歪。|这周走到中间啦。我们在这一页合张影，我来画。"),
            Lines("星期四见。今天的问候有四个拍子，最后一下给你敲。|周四好。我替这页选了淡青色，小纸船漂上去正合适。|星期四的小剧场开门啦，第一排的软座给你留着。|周四遇见你。我刚打好一个蝴蝶结，两边终于差不多大。"),
            Lines("星期五见。我刚在本周喜欢的那一页贴了个小星星。|周五问好！要不要给这几天的故事起一个小标题？|周五这封信我用了橘色信封，拆开就是一句：见到你很高兴。|星期五的圆舞曲还差最后一拍，我用尾巴补上了。"),
            Lines("周六好，桌角的小剧场照常开演，坐垫归你挑。|星期六的问好我写在车票上，终点站由你填。|周六见。要是今天能变出一间小铺子，你想卖花还是卖唱片？|星期六，来挑张唱片吗？我负责把袖口扎紧，免得碰到唱针。")
        };
        internal string ClockGreeting(int hour,out string pose)
        {
            int part=hour<5 ? 0 : hour<11 ? 1 : hour<14 ? 2 : hour<18 ? 3 : hour<22 ? 4 : 5;
            pose=part==0 || part==5 ? "lantern" : part==2 ? "picnic" : part==3 ? "tea" : "wave";
            return Mature ? Greeting(hour) : Vary(ClockLines[part]);
        }
        internal string WeekGreeting(DayOfWeek day,out string pose)
        {
            pose=day==DayOfWeek.Saturday || day==DayOfWeek.Sunday ? "map" : "write";
            return Mature ? "星期"+"日一二三四五六"[(int)day]+"好。"+Vary(GentleWeek) : Vary(WeekLines[(int)day]);
        }
        internal static int WeatherGroup(WeatherReport r) {
            if(r.Code>=95) return 2;
            if((r.Code>=71 && r.Code<=77)||r.Code==85||r.Code==86) return 1;
            if(r.Code>=51 && r.Code<=82) return 0;
            if(r.Code==45 || r.Code==48) return 3;
            if(r.Feels>=29 || r.Temperature>=31) return 4;
            if(r.Feels<=9 || (r.Temperature<=9 && r.Feels<=14)) return 5;
            if(!r.Daylight) return 8;
            return r.Code<=1 ? 6 : 7;
        }
        internal string DeskGreeting(PetState state, WeatherPlace city, bool currentWeather, DateTime local, bool returned, out string pose)
        {
            string prefix=returned ? (random.Next(2)==0 ? ReadHelloPage(7,out pose) : Mature ? MatureLine("return") : Vary(WelcomeBack)) : "";
            int choice=random.Next(10);
            if(city!=null && city.Report!=null && currentWeather && (choice<5 || returned)) {
                var r=city.Report;
                pose=WeatherGesture(r);
                // Keep the displayed action's own line as the last words of the greeting.
                string detail=random.Next(2)==0 ? Vary((Mature ? ElegantWeather : ChibiWeather)[WeatherGroup(r)])+Line(pose) : WeatherActionLine(r,pose);
                return prefix+city.Name+"的天气卡写着"+WeatherFeed.Summary(r.Code)+"，"+r.Temperature.ToString("0.#",CultureInfo.InvariantCulture)+"°C。"+detail;
            }
            if(returned && choice<3)return ReadHelloPage(7,out pose);
            if(random.Next(2)==0)return prefix+IllustratedHello(city,local,out pose);
            if(choice==5 || choice==6) return prefix+ClockGreeting(local.Hour,out pose);
            if(choice==7) return prefix+WeekGreeting(local.DayOfWeek,out pose);
            if(choice==8) return prefix+CareGreeting(state,local.Hour,out pose);
            if(city!=null && Math.Abs(city.Latitude)<20) {
                pose="wave"; return prefix+local.Month+"月见。"+Vary(Mature ? MonthHello : MonthNotes);
            }
            int season=SeasonOf(local.Month,city==null?1:city.Latitude);
            pose=SeasonGesture(season);
            return prefix+Vary((Mature ? QuietSeason : Seasons)[season])+Line(pose);
        }
    }

    public sealed partial class Companion
    {
        [StructLayout(LayoutKind.Sequential)] private struct IdleSample { internal uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref IdleSample sample);
        DateTime nextInputSample, lastDeskGreeting, previousSample;
        DateTime nextInterlude=DateTime.UtcNow.AddMinutes(5);
        ActionScene previousInterlude;
        bool away;
        static TimeSpan DesktopIdle()
        {
            var s=new IdleSample {Size=8};
            return GetLastInputInfo(ref s) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount-s.Time)) : TimeSpan.Zero;
        }
        internal string GreetingOnRequest(bool returned, out string pose)
        {
            var p=CurrentPlace;
            bool fresh=p!=null && p.Report!=null && p.Report.Fresh && !WeatherFailed(p);
            string line=voice.DeskGreeting(State,p,fresh,DateTime.Now,returned,out pose);
            Save();
            if(pet!=null && !State.Quiet && !State.Sleeping && FocusStatus=="idle" && !SceneRunning && !pet.Flying) pet.Say(line,pose);
            lastDeskGreeting=DateTime.UtcNow;
            return line;
        }
        private void GreetAtDesk(bool returned)
        {
            string pose;
            GreetingOnRequest(returned,out pose);
        }
        internal void TickDeskGreeting()
        {
            if(pet==null) return;
            DateTime now=DateTime.UtcNow;
            if(now<nextInputSample) return;
            nextInputSample=now.AddSeconds(5);
            TimeSpan idle=DesktopIdle();
            if(idle.TotalMinutes>=12 || (previousSample!=DateTime.MinValue && (now-previousSample).TotalMinutes>=12)) away=true;
            previousSample=now;
            bool returned=away && idle<TimeSpan.FromSeconds(20);
            if(!State.ProactiveHello) {away=false;return;}
            if(!pet.IsVisible || State.Quiet || State.Sleeping || FocusStatus!="idle" || SceneRunning || ArcadeEngaged ||
                pet.Flying || !pet.CanOfferHello || idle.TotalMinutes>=6 || (studio!=null && studio.IsKeyboardFocusWithin)) return;
            if(returned) away=false;
            if(CurrentPlace!=null) AutoRefreshWeather();
            if(returned && (now-lastDeskGreeting).TotalMinutes>=10) {
                GreetAtDesk(true); nextAmbient=now.AddMinutes(rng.Next(12,21));return;
            }
            if(now<nextAmbient) return;
            nextAmbient=now.AddMinutes(rng.Next(12,21));
            if(TryAmbientScene(pet,now,true)) return;
            if(State.ActionFrequency==0 || rng.Next(4)!=0) GreetAtDesk(false);
            else if(rng.Next(3)!=0) pet.Say(voice.Ambient(State),CareMood.From(State).Pose);
            else PerformGesture(DrawIdleAction());
        }

        // Both idle schedulers draw from one cooldown. Extra residents never add rolls.
        internal bool TryAmbientScene(PetWindow origin, DateTime now, bool greeting)
        {
            return TryAmbientScene(origin,now,greeting,DesktopReadyForScene);
        }

        static bool DesktopReadyForScene()
        {
            return DesktopIdle().TotalMinutes<6 && DesktopAcceptsAwareness();
        }

        private bool TryAmbientScene(PetWindow origin, DateTime now, bool greeting, Func<bool> desktopReady)
        {
            if(State.ActionFrequency==0 || origin==null || origin!=pet || now<nextInterlude || State.Quiet || State.ReducedMotion ||
                !State.ProactiveHello || State.Sleeping || FocusStatus!="idle" || EchoEncounterActive ||
                SceneRunning || ArcadeEngaged || alarmNotice!=null || (studio!=null && studio.IsKeyboardFocusWithin)) return false;
            if(rng.Next(greeting?6:18)!=0 || !desktopReady()) return false;
            var candidates=IdleSceneChoices(State,previousInterlude);
            string next=DrawVaried(Array.ConvertAll(candidates,s=>s.Key),recentAmbientScenes,rng,null);
            previousInterlude=Array.Find(candidates,s=>s.Key==next);
            nextInterlude=now.AddMinutes(State.ActionFrequency==1 ? rng.Next(45,61) : State.ActionFrequency==3 ? rng.Next(15,22) : rng.Next(30,39));
            nextAmbient=now.AddMinutes(rng.Next(12,21));
            PlayScene(previousInterlude);
            return true;
        }
        internal static ActionScene[] IdleSceneChoices(PetState state,ActionScene last)
        {
            bool tired=state.Energy<40 || state.Fullness<25;
            return Array.FindAll(ActionScene.ForForm(state.MatureForm),scene=>(last==null || scene.Key!=last.Key) && (!tired || scene.Key=="sleeve" ||
                scene.Key=="pillow" || scene.Key=="shellphone" || scene.Key=="paperboat" || scene.Key=="lullaby"));
        }
    }
}
