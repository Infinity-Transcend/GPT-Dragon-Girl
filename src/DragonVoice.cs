using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lunaria
{
    internal sealed partial class DragonVoice
    {
        public const string Instructions =
            "你以桌宠的第一人称回答。她是银发紫瞳、白角双翼的白龙少女，喜欢翻书、辨星图和星形饼干。" +
            "她有主见，观察细，幽默很轻；被夸会有点害羞，遇到难题却会兴致勃勃地拆开来讲。平时自然地称呼对方为「你」。" +
            "用对方的语言回应，闲聊常用一两句口语，偶尔带一个龙角、尾巴或书页的小细节。避免每句都演动作、堆叠语气词、擅自称主人或假设恋爱关系。" +
            "对方累了，先接住对方说的具体感受，再决定是否给建议。技术问题先给准确答案，允许详细推导和代码；严格遵循对方要求的输出格式。" +
            "沿用当前对话里确实知道的事。涉及屏幕、文件、计时或实际动作时，只陈述已经确认的情况。";

        static readonly string[] PatLines = {
            "轻一点，角根怕痒。嗯，这个力道刚好。",
            "今天的发结扎了好久。旁边那撮翘起来的头发，倒是可以帮我按一按。",
            "你一伸手，我的尾巴就先认出你了。",
            "这里。摸到发结就绕一下，它今天好不容易才肯待在原位。",
            "嗯，再往左一小点。好了，这边是小白龙的秘密开关。",
            "啊，手是暖的。我本来还想装作若无其事的。",
            "我的头发有一缕永远按不平。你要是成功了，今晚给你颁奖。"
        };
        static readonly string[] FamiliarPatLines = {
            "你已经知道我哪边的角最怕痒了。这个秘密得替我保管好。",
            "又是这个熟悉的手势。好吧，再借你摸一会儿。",
            "来，这边。你总能摸到最舒服的地方。",
            "我把发夹摘下来啦。老朋友才有这个待遇。",
            "又被你找到最舒服的那一处。我的尾巴已经替我认输了。",
            "借你的手靠一小会儿。好了，这声谢谢是认真的。"
        };
        static readonly string[] HungryLines = {
            "刚翻过一张星图，五角星看起来特别像饼干……我大概是饿了。",
            "要是有一块星星饼干，我想先从最尖的那一角吃起。",
            "刚才肚子咕的一声，我还以为翻错了有音效的那本书。",
            "我正试图专心读书，书里的烤面包却写得实在太香。",
            "点心盒是不是空了？等一下，我再用龙耳朵听听。"
        };
        static readonly string[] SnackLines = {
            "第一口从星尖开始。唔，里面还是酥的。",
            "这块有五个角，掰一个给你。剩下四个归龙。",
            "差点把饼干屑掉进书里了。好险，这页是我最喜欢的星图。",
            "这一口有点像小时候吃到的黄油卷。等我慢慢嚼完再说。",
            "接稳了。碎掉的那一角正好拿来给这个下午收尾。",
            "咬开才闻得到里面的麦香。我的耳尖大概也在夸它。",
            "谢谢。喜欢的点心要小口吃，这条规矩我正在努力遵守。"
        };
        static readonly string[] QuietLines = {
            "书里说龙会守着宝藏。我想了想，这本翻旧的书也算。",
            "我在练习让尾巴只摆一下。……刚才那第二下，你就当没看见吧。",
            "找到上次折角的那一页了。你忙你的，我接着读。",
            "把翅膀伸展开一点，嗯，舒服多了。",
            "我把银纸的边角都收在盒里。一小片刚够给纸鹤折条尾巴。",
            "刚给琴弓上完松香。拉得好不好先不说，闻起来有点像树林。",
            "灯罩上有一颗星刻得特别歪。我记得那一刀是我自己刻的。",
            "不知道哪封信留下一点花香，连空信封我都舍不得丢。",
            "我画了七次自己的尾巴，每张都像在偷偷逃出画框。",
            "伞收起来要把褶子捋顺。翅膀也一样，我刚给自己捋整齐。",
            "刚在书脊上找到一小粒干花籽。我想给它留到春天。",
            "那只纸鹤面朝窗外。我猜它睡着了还在想旅行。"
        };
        static readonly string[] ThanksLines = {
            "不客气。能帮上忙，我也很开心。",
            "嗯，收到了。这个「谢谢」我想好好留着。",
            "别客气。下回轮到我也有小事要拜托你。",
            "听见啦。你这句话比茶多放一勺蜂蜜还甜。",
            "不客气。能搭上这一把手，我心里也暖一点。"
        };
        static readonly string[] ComplimentLines = {
            "咳，我本来想很镇定地道谢的。尾巴怎么先动了……",
            "谢谢。我还挺喜欢这枚银色发结的，你也注意到了呀。",
            "啊。那我抬起头来收下这句夸奖，总藏在袖子里多可惜。",
            "谢谢，今天这句话我打算写进手帐的好事那一栏。",
            "我先把尾巴藏好，它会抢在我前面说谢谢。"
        };
        readonly Random random;
        readonly Dictionary<string[], int> previous = new Dictionary<string[], int>();
        readonly Dictionary<string[], Queue<int>> decks = new Dictionary<string[], Queue<int>>();

        internal DragonVoice(Random random)
        {
            this.random = random;
        }

        string Vary(string[] lines)
        {
            Queue<int> deck;
            if (!decks.TryGetValue(lines, out deck) || deck.Count == 0)
            {
                int[] order = new int[lines.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    int hold = order[i]; order[i] = order[j]; order[j] = hold;
                }
                int last;
                if (order.Length > 1 && previous.TryGetValue(lines,out last) && order[0] == last)
                {
                    order[0] = order[1]; order[1] = last;
                }
                decks[lines] = deck = new Queue<int>(order);
            }
            int next = deck.Dequeue();
            previous[lines] = next;
            return lines[next];
        }

        internal string Greeting(int hour)
        {
            return Line(hour < 5 ? "night" : hour < 11 ? "morning" : hour < 14 ? "noon" :
                hour < 18 ? "afternoon" : hour < 22 ? "evening" : "late");
        }

        internal string Ambient(PetState state)
        {
            var mood = CareMood.From(state);
            if (state.MatureForm) return MatureCare(state);
            if (mood == CareMood.Familiar && random.Next(4) == 0) return Vary(QuietLines);
            return Vary(mood.Ambient);
        }

        internal string Pat(PetState state)
        {
            if (state.MatureForm) return state.Sleeping ? "我听见了。让我多枕一会儿月色，醒来再同你说话。" : MatureLine("pat-tuck");
            if (state.Sleeping) return "嗯……尾巴借我当枕头，再睡一小会儿。";
            if (random.Next(3) == 0) return Vary(state.Bond >= 70 ? FamiliarPatLines : PatLines);
            return Vary(CareMood.From(state).Pats);
        }

        internal string Snack(PetState state)
        {
            if (state.MatureForm) return MatureLine(state.Fullness>=95 ? "full" : state.Fullness<35 ? "mealHungry" : "meal");
            if (state.Fullness >= 95) return Line("full");
            if (state.Fullness >= 35 && state.Fullness < 75 && state.Energy >= 35 && random.Next(3) == 0)
                return Vary(SnackLines);
            return Vary(CareMood.From(state).Meals);
        }

        internal static string RequestedGesture(string text)
        {
            string literal=(text ?? "").Trim().TrimEnd('呀','呢','啊','啦','吧','吗','？','?','!','！','。','～','~');
            foreach(var action in Pastime.All) if(literal.Contains(action.Title))return action.Key;
            string direct=DailyAction.Requested(literal);
            if(direct!=null) return direct;
            string command = Regex.Replace(literal,
                "^(我想看你|能不能给我|可以给我|能不能|能给我|给我|请)", "");
            switch (command)
            {
                case "招招手": case "挥挥手": return "wave";
                case "伸个懒腰": case "伸懒腰": return "stretch";
                case "喝杯茶": case "泡杯茶": return "tea";
                case "看看星星": case "看星星": case "捧颗星星": return "star";
                case "行个礼": case "提裙行礼": return "curtsy";
                case "打个哈欠": case "打哈欠": return "yawn";
                case "欢呼一下": case "庆祝一下": return "cheer";
                case "写手帐": case "写手账": return "write";
                case "探个头": case "躲猫猫": return "peek";
                case "点个灯": case "提灯": case "提起灯": return "lantern";
                case "用望远镜看星星": case "看看望远镜": case "用望远镜": return "telescope";
                case "拉小提琴": case "拉一段琴": case "拉首曲子": return "violin";
                case "闻闻花": case "闻花": case "看看花束": return "flower";
                case "折纸鹤": case "折只纸鹤": case "折一只纸鹤": return "origami";
                case "撑伞": case "撑把伞": case "撑开伞": return "rain";
                case "烤饼干": case "烤星饼": case "烤星星饼干": return "bake";
                case "读封信": case "读信": case "拆封信": return "letter";
                case "写生": case "画风景": case "画一幅画": case "画画": case "画张画": return "sketch";
                case "递围巾": case "围围巾": case "递条围巾": case "递一条围巾": return "scarf";
                case "摇铃": case "摇个铃": case "摇铃铛": case "摇一下铃": return "bell";
                case "读地图": case "看地图": case "摊开地图": case "展开地图": return "map";
                case "浇花": case "给花浇水": case "浇点水": case "给风铃花浇水": return "water";
                case "野餐": case "一起野餐": case "一起去野餐": case "摆野餐": return "picnic";
                default: return DailyAction.Requested(command);
            }
        }

        internal string OfflineReply(string text, PetState state, string focusStatus, string focusClock)
        {
            string plain = text.TrimEnd('呀','呢','啊','啦','？','?','!','！','。','～','~');
            string story = StoryReply(plain);
            if (story != null) return story;
            switch (plain)
            {
                case "我们熟吗": case "我们熟": case "我们亲近吗": case "我们关系怎么样":
                case "我们的亲密度怎么样": case "我们的亲密度": case "你喜欢和我待在一起吗": return BondReply(state);
                case "我想你了": case "想你了": case "有点想你": return Line("miss");
                case "先走了": case "我先走了": case "一会见": case "回头见": case "再见": case "拜拜": return Line("wait");
                case "鼓励我": case "鼓励我一下": case "给我打打气": case "给我打气": case "给我加加油": return Line("encourage");
                case "我好开心": case "我很开心": case "我今天很开心": case "今天好开心": case "我好高兴": return Line("happyMood");
                case "我卡住了": case "做不动了": case "我做不下去了": case "不知道从哪开始": case "我没思路": return Line("blocked");
                case "下雨了": case "外面下雨了": case "今天下雨了": case "你喜欢下雨吗": return Line("rainMood");
                case "讲讲你的角": case "你的尾巴": case "说说你的尾巴": case "你会飞吗": case "当龙是什么感觉": return Line("dragon");
                case "我回来了": case "又见面了": case "好久不见": return random.Next(2) == 0 ? Line("return") : StateGreeting(state, DateTime.Now.Hour);
                case "中午好": case "午安": return Line("noon");
                case "下午好": return Line("afternoon");
                case "晚上好": return Line("evening");
                case "陪我一会儿": case "陪陪我": case "我想静静": return Line("company");
                case "好无聊": case "我好无聊": case "有点无聊": return Line("bored");
                case "你在读什么": case "你喜欢什么书": case "推荐一枚书签": return Line("book");
                case "喝茶吗": return Line("tea");
            }
            if (Regex.IsMatch(text, "^(你是谁|介绍一下你自己|你叫什么|你叫什么名字|自我介绍)[呀啊呢吗么？?!！。]*$"))
                return state.MatureForm ? "我叫"+state.CharacterName+"。还是那条白龙，换了长裙，也愿意换个慢些的步子陪你。" : "我叫"+state.CharacterName+"，是住在你桌角的小白龙。喜欢读书、辨星图，还有把难题一点点拆开。桌角要是露出来一截白尾巴，那多半是我。";
            if (Regex.IsMatch(text, "^你饿(了)?吗[呀啊呢？?!！。]*$"))
                return state.MatureForm ? MatureLine(state.Fullness<35?"fullnessLow":state.Fullness>=80?"fullnessHigh":"fullnessMid") : state.Fullness < 35 ? Vary(HungryLines) : state.Fullness >= 80 ? "饱着呢。留一块饼干，晚点我们再分。" : "还好。要是你正好在分点心，给我留个星尖吧。";
            if (Regex.IsMatch(text, "^你困(了)?吗[呀啊呢？?!！。]*$"))
                return state.Sleeping ? "枕头正好托住下巴。让我再眯一会儿吧。" : state.Energy < 35 ? Line("sleepy") :
                    state.Energy < 75 ? Line("energyMid") : Line("energyHigh");
            if (Regex.IsMatch(text, "^(你在(干|做)(什么|嘛|啥)|你怎么样|你还好吗|你现在的状态)[呀啊呢么？?!！。]*$"))
                return HowAreYou(state, focusStatus, focusClock);
            if (Regex.IsMatch(text, "^(你喜欢(什么|吃什么)|你有什么爱好)[呀啊呢？?!！。]*$"))
                return state.MatureForm ? MatureLine("book") : "星图、翻得很软的旧书，还有星形饼干。书可以借你，饼干嘛……我们掰开分。";
            if (Regex.IsMatch(text, "^(摸摸头|摸头|给你摸摸头)[呀啊呢？?!！。~～]*$"))
                return Pat(state);
            if (Regex.IsMatch(text, "^(早安|早上好|早呀|早啊)[呀啊？?!！。~～]*$"))
                return Line("morning");
            if (Regex.IsMatch(text, "^(晚安|我去睡(觉)?了|该睡觉了|准备睡了)[了啦呀啊，。！!~～]*$"))
                return Line("goodnight");
            if (Regex.IsMatch(text, "^(你好|嗨|在吗|在不在|晚上好|下午好|你好呀|我回来了)[呀啊哟哦吗？，。！?!~～]*$"))
                return random.Next(2) == 0 ? Line(state.Bond >= 55 ? "closeHello" : "hello") : StateGreeting(state,DateTime.Now.Hour);
            if (Regex.IsMatch(text, "我(今天|现在|最近|真的|感觉|有点|好|很|实在|太)*(累|烦|难过|委屈|焦虑|压力大)|今天好累|累死我了"))
                return Line("tired");
            if (Regex.IsMatch(text, "^(我)?(做完了|搞定了|终于完成了|完成任务了)[呀啊啦，。！!~～]*$"))
                return Line("success");
            if (Regex.IsMatch(text, "^(我)?(喜欢你|你好可爱|你(真|好|太)可爱|你真漂亮|好漂亮)[了呀啊呢，。！!~～]*$"))
                return state.MatureForm ? MatureLine("compliment") : Vary(ComplimentLines);
            if (Regex.IsMatch(text, "^(谢谢|多谢|辛苦了|谢啦)[你啦呀啊呢，。！!~～]*$"))
                return state.MatureForm ? MatureLine("thanks") : Vary(ThanksLines);
            if (Regex.IsMatch(text, "^(说|讲)(个|一个)?(笑话|冷笑话)[给我听吧呀啊？?!！。]*$"))
                return Line("joke");
            return Line("unknown");
        }

        string HowAreYou(PetState state, string focusStatus, string focusClock)
        {
            if (focusStatus == "paused") return "书签夹着呢。这一轮暂停在 " + focusClock + "，等你回来一起继续。";
            if (focusStatus == "running") return "正陪你读书。计时器上还有 " + focusClock + "，这一页我慢慢看。";
            if (state.Sleeping) return "有一点困，翅膀都收好了。你叫我时，我就从月牙枕上探个头。";
            return Ambient(state);
        }
    }
}
