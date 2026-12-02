using System;
using System.Globalization;

namespace Lunaria
{
    // Each group pairs hands, props and conversation with the same activity.
    // All arrays are stable references so DragonVoice can shuffle them without repeats.
    internal sealed class CareMood
    {
        internal readonly string Pose, Caption, PatPose, MealPose;
        internal readonly string[] IdlePoses, Greetings, Ambient, Pats, Meals;
        CareMood(string pose, string caption, string idle, string patPose, string mealPose,
            string hello, string ambient, string pat, string meal)
        {
            Pose = pose; Caption = caption; IdlePoses = idle.Split('|');
            PatPose = patPose; MealPose = mealPose;
            Greetings = hello.Split('|'); Ambient = ambient.Split('|'); Pats = pat.Split('|'); Meals = meal.Split('|');
        }

        internal static readonly CareMood Worn = new CareMood("picnic", "想和你坐下来吃点东西。", "picnic|yawn|tea", "shy", "picnic",
            "野餐垫铺好了。我们慢慢坐，慢慢吃？|你来得正好，一起把苹果切开吧。|我抱着篮子打了个盹。还好，苹果一个也没滚走。",
            "我刚刚差点把餐巾当成被子。我们先挑块面包吧。|野餐垫的一半给你。吃完苹果，我想在这里歇一会儿。|我把起身够不着的那块饼放到你手边。够得到的这块归我。|我想省一点力气，所以今天的野餐离桌角只有两步路。",
            "摸摸就有力气把篮子打开啦。你挑，我慢慢醒个神。|手心真暖。等我吃两口，就把这点困意还给枕头。|我把角往旁边挪了。这样靠一小会儿，谁都不会被硌到。",
            "来得正好。我坐着小口吃，等会儿也让翅膀歇歇。|先吃这枚小星尖。谢谢你，另一块我想留给睡醒的自己。|饼干和坐垫都齐了。我今天最喜欢的地方就是这里。");
        internal static readonly CareMood Hungry = new CareMood("picnic", "想分一份野餐，篮子已经提来了。", "picnic|bake|tea", "happy", "snack",
            "我刚把野餐垫抖开。来，篮子一起打开才热闹。|第一件事想问你，苹果切薄片还是四瓣？|你闻，篮子里藏了一颗肉桂星饼。",
            "苹果留下的甜味都在指尖。我有点饿，你想陪我拆哪一包？|野餐垫上刚好有两格空白，一格放杯子，一格放你的手。|好奇怪，盯着食谱看一会儿，书签也长得像饼干。|我把篮盖打开一点点，面包香已经替我跑出来打招呼了。",
            "肚子叫归叫，它可抢不走这次摸头。|谢谢，我连尾巴尖都松快了。一会儿陪我尝块饼？|你听，刚才那个咕噜声其实是肚子也想问好。",
            "正想来一口！这枚酥得轻轻一碰就掉了颗星角。|谢谢你记得。第一口的麦香特别清楚，我慢慢吃。|这一块进肚子，下一块可以和你掰开分。");
        internal static readonly CareMood Drowsy = new CareMood("scarf", "有点困，正把柔软的围巾摊开。", "scarf|letter|yawn", "shy", "tea",
            "我把围巾的另一头给你，咱们轻轻说话。|给你留了软乎乎的一端。我的耳尖已经快埋进去啦。|我醒着呢。声音可能像刚从棉线里钻出来。",
            "今天读到很慢的一章。你愿意的话，我们一人捏着围巾的一头。|羊毛上有个小线圈，很适合困的时候用手指慢慢绕。|我想陪你安静坐着。尾巴放在这里就不会滑下椅子啦。|眼皮比书签还先落下来。我把最软的地方分给你。",
            "这一下好轻。我就眯着眼睛受用一会儿。|你摸摸角尖，它还醒着。其余的小龙正在排队打盹。|手放在这儿就很好。我想把这份安静多留一口呼吸。",
            "我接住点心啦。慢慢嚼几口，再喝一口热茶。|谢谢，酥屑落在围巾上了。我用手心接着吃。|这块点心配一小口茶正好，吃完想把枕头拖过来。");
        internal static readonly CareMood Excursion = new CareMood("map", "精神很好，吃饱后想带你逛逛。", "map|sketch|telescope|bell", "cheer", "bake",
            "地图展开了！体力和干粮都充足，今天由你指路。|要不要挑条没走过的小路？我连回程的折角都做好了。|我刚吃饱，手劲正好能把这张大地图铺平。来看看。",
            "从纸上的溪流数到第三座桥，我们就停下来画画。|路线已经圈好了。我负责背袋子，你负责发现有趣的小事。|你看这条小路，居然绕出一只兔耳朵。绕远一点我也走得动。|我想把今天的好精神用来陪你逛一整页地图。",
            "被摸头的小向导已就位！你指目的地，我替你看路。|我的尾巴在地图上扫出了一个圈。要不就去圈里看看？|我本来想行个礼，尾巴忙着先跟你击了个掌。",
            "刚吃得很满足，这一份先装进路上的点心袋。|谢谢啦。我把饼干用纸包好，等到观景台和你对半分。|苹果已经塞满一个口袋了。这次我拿来当路上的储备。");
        internal static readonly CareMood Content = new CareMood("water", "肚子暖暖的，想和你照顾窗边的花。", "water|flower|sketch", "happy", "picnic",
            "我的午后小花园开门啦。刚吃饱，我们慢慢看。|我这里有一盆风铃花，挪到我们中间好不好？|来得巧。我的肚子填好啦，现在轮到花盆喝水。",
            "你帮我看看盆底，渗出一滴水就够啦。|我已经吃饱了，正在数今天新开的花。一、二……还有一朵躲在叶背。|饼干盒收起来了。我们来给这株小花画张肖像吧。|叶尖的水珠快落了。我们猜猜它会掉在哪片叶子上？",
            "吃饱被摸头，连翅膀都想懒洋洋地晒会儿。|我把壶放稳啦。来，挠耳朵的时候别碰到这片花瓣。|手心和刚晒过的花盆一样暖。我想再待一小会儿。",
            "已经吃得暖乎乎了。这份点心收进篮子，留给下一次野餐。|肚子现在很满足，谢谢你还惦记我。这枚苹果带到路上吧。|我把这张纸包仔细折好，晚点我们再一起拆。");
        internal static readonly CareMood Lively = new CareMood("bell", "精神正好，想给你摇一声小铃。", "bell|violin|map|cheer", "cheer", "snack",
            "给你摇一下我的小铜铃。今天我手腕特别有劲。|精神满满的小白龙来报到，你来定第一件事。|来啦！你猜我能让铃铛的余音留多久？",
            "我想教尾巴打拍子。目前它一高兴就比铃声抢半拍。|绸结绑得很结实。下一声我想摇得又短又清楚。|咱们来个小合奏吧。你敲桌面，我给你数拍。|力气正好，连摇完三声都想把笑留到第四拍。",
            "嗯！连发梢都想跳一下。我把这阵开心分你一半。|角尖被摸得痒痒的，我只好把笑放进翅膀里。|摸头收到。给你回一个尾巴尖的碰拳。",
            "跑前跑后正好来一口。你看，我接点心的手可稳了。|有茶有饼，今天的排练能多唱一段间奏。|这一口咽下去，尾巴又想跟你一起打拍子啦。");
        internal static readonly CareMood Meeting = new CareMood("sketch", "想和你一起画张初识的小像。", "sketch|curtsy|flower|peek", "shy", "snack",
            "这本画册才翻开，你喜欢什么颜色？第一页想听你的。|我还在熟悉这个桌角。可以从画一张小像开始吗？|你好呀。我削了两支铅笔，软的那支给你先挑。",
            "我画了两个小杯子。你挑一个，我就记住它的花纹。|要不要给这一页起个名字？我还留着第一行。|我把橡皮擦切成星星形，就是舍不得用掉第一个角。|画册空着好多页，刚好留给以后慢慢认识的小事。",
            "啊，谢谢。我的角根有点痒，这一边摸起来最舒服。|我们发现了第一件事，原来我被摸头会悄悄翘尾巴。|我稍微低低头。嗯，这个高度对你刚好吧？",
            "谢谢！我习惯从星尖咬起。你吃饼干也有习惯吗？|我把这份心意画进小册子吧，一颗饼旁边写个小小的你。|第一口特别香。下次让我给你留一个最好看的角。");
        internal static readonly CareMood Familiar = new CareMood("tea", "茶晾得正好，想和你聊会儿天。", "tea|origami|write|sketch", "happy", "snack",
            "来，茶已经晾了一会儿。你坐我的老位置也行。|今天有空一起闲坐吗？我正想听听你的新鲜事。|我把那只好拿的杯子推过来啦。一会儿聊什么都行。",
            "我们给茶取个名字吧。它闻起来有点像刚拆开一本书。|杯垫我放里一点，你伸手的时候就不会碰翻。|我挑的茶叶浮起来像小船。你看那两片正在并排走。|风从纸页上翻过去，像有个心急的小读者。坐近些一起看？",
            "这个位置正好。你的手再偏一点，角上挂的流苏就要晃啦。|一摸头，尾巴尖就从杯子后面探出来了。|嗯，我把茶杯放好，专心享受一下。",
            "我倒茶，你递饼，配合得刚刚好。|这枚饼我先掰开，烤得最酥的边留给你。|茶正好晾到入口，我们慢慢吃。");
        internal static readonly CareMood Close = new CareMood("letter", "想把手写的小信亲手递给你。", "letter|scarf|violin|sketch", "shy", "picnic",
            "写给你的信折得有点歪，我想亲手交给你。|我刚写完一句最想对你说的话。你来得好巧。|我把你的座位留在灯边。信可以慢慢读，先坐下。",
            "信纸最后还有一寸空白。我想把它留给你今天最开心的那一刻。|信封里夹着书店的干花瓣。放久一点，也能想起那天的味道。|我们这么熟了，我还是喜欢郑重地写一次你的名字。|我想把这句话悄悄写给你，拆开信封的时候再笑。",
            "这个力道太熟悉了，尾巴都不等我抬头就认出你啦。|你揉揉这一撮头发。我可喜欢每次都往这里翘的小倔脾气。|来，这次换我用角尖轻轻碰一下你的手背。",
            "熟悉的点心也能吃出新味道，大概是因为这回有你陪着。|我把篮子往中间推一推。像往常那样，好东西见面分。|今天我先挑了最酥的边，把最完整的星尖留给你。");

        internal static CareMood From(PetState state)
        {
            if (state.Fullness < 35 && state.Energy < 35) return Worn;
            if (state.Fullness < 35) return Hungry;
            if (state.Energy < 35) return Drowsy;
            if (state.Energy >= 75 && state.Fullness >= 75) return Excursion;
            if (state.Fullness >= 75) return Content;
            if (state.Energy >= 75) return Lively;
            return state.Bond < 30 ? Meeting : state.Bond < 70 ? Familiar : Close;
        }
    }

    internal sealed partial class DragonVoice
    {
        internal string StateGreeting(PetState state, int hour)
        {
            if(state.MatureForm) return MatureLine(hour<5?"night":hour<11?"morning":hour<14?"noon":hour<18?"afternoon":hour<22?"evening":"late")+MatureCare(state);
            var mood = CareMood.From(state);
            return (hour < 5 ? "夜里好。" : hour < 11 ? "早安。" : hour < 14 ? "午安。" :
                hour < 18 ? "下午好。" : hour < 22 ? "晚上好。" : "夜深啦。") + Vary(mood.Greetings);
        }

        internal string CareGreeting(PetState state, int hour, out string pose)
        {
            if (random.Next(3) == 0) { pose = "wave"; return Greeting(hour); }
            pose = CareMood.From(state).Pose; return StateGreeting(state, hour);
        }

        internal string IdlePose(PetState state, string last)
        {
            string pose = Vary(CareMood.From(state).IdlePoses);
            return pose == last ? Vary(CareMood.From(state).IdlePoses) : pose;
        }

        internal string BondReply(PetState state)
        {
            return Line(state.Bond < 30 ? "bondNew" : state.Bond < 70 ? "bondKnown" : "bondClose");
        }
    }

    public sealed partial class Companion
    {
        internal string CarePose { get { return FocusStatus != "idle" ? "focus" : State.Sleeping ? "sleep" : CareMood.From(State).Pose; } }
        internal string CareCaption { get { return FocusStatus == "paused" ? "专注已暂停，书签夹好啦。" : FocusStatus == "running" ?
            "正在陪你专注。" : State.Sleeping ? "正在打盹，轻轻唤醒她吧。" : State.MatureForm ? MatureCaption : CareMood.From(State).Caption; } }
        string MatureCaption { get { return State.Fullness<35 ? "想和你分一份热食。" : State.Energy<35 ? "正敛翼小坐，愿与你安静相伴。" : State.Energy>=75 ? "舒展了双翼，等你一起出发。" : State.Fullness>=75 ? "用过茶点，正想缓步消食。" : State.Bond>=70 ? "把灯下最舒适的位置留给了你。" : "正读一卷旧书，等你坐到身旁。"; } }
        internal string IdleCarePose(string last) {
            var city=CurrentPlace;
            if(State.Energy>=35 && State.Fullness>=35 && city!=null && city.Report!=null &&
                city.Report.Fresh && !WeatherFailed(city) && rng.Next(3)==0) return voice.WeatherGesture(city.Report);
            return voice.IdlePose(State, last);
        }

        internal string AskCareMeter(string meter, out string pose)
        {
            string reply;
            if (meter == "亲密度") {
                pose = State.Bond < 30 ? "curtsy" : State.Bond < 70 ? "tea" : "scarf";
                reply = voice.BondReply(State);
            } else if (meter == "精力") {
                pose = State.Energy < 35 ? "yawn" : State.Energy < 75 ? "sketch" : "bell";
                reply = voice.Line(State.Energy < 35 ? "energyLow" : State.Energy < 75 ? "energyMid" : "energyHigh");
            } else if (meter == "饱腹感") {
                pose = State.Fullness < 35 ? "picnic" : State.Fullness < 75 ? "tea" : "bake";
                reply = voice.Line(State.Fullness < 35 ? "fullnessLow" : State.Fullness < 75 ? "fullnessMid" : "fullnessHigh");
            } else throw new ArgumentOutOfRangeException("meter");

            // Only the panel answers during a nap or focus session. Reading a
            // meter must never wake her, interrupt a timer or send a chat turn.
            if (State.Sleeping || FocusStatus != "idle") {
                pose = CarePose;
                if (meter == "亲密度") return State.Bond < 30 ? "又多认识你一点了。桌角一直给你留着位置。" :
                    State.Bond < 70 ? "身边有熟悉的人，连安静都有了暖意。" : "有你在，我可以很放心地做自己的事。";
                if (meter == "精力") return State.Energy < 35 ? "我想让翅膀休息一下，有你在旁边就很好。" :
                    State.Energy < 75 ? "现在这点精神刚刚好，等会儿我们还能一起走走。" : "我把充足的精神留着，等会儿陪你去挑一条喜欢的小路。";
                return State.Fullness < 35 ? "下一顿想和你分一份野餐，先把格子布留在桌边吧。" :
                    State.Fullness < 75 ? "肚子正舒服，我们把下午茶留到晚一点。" : "已经吃饱了，下一块饼干我想给你留着。";
            }
            if (pet != null && !State.Quiet) pet.Say(reply,pose);
            return reply;
        }

        internal string CareContext()
        {
            return string.Format(CultureInfo.InvariantCulture,
                " 当前桌宠状态（0–100）为亲密度{0}、精力{1}、饱腹感{2}。{3} 涉及她的心情或陪伴时结合实际状态回答，始终亲近对方。其他话题自然作答，无需主动报数。",
                State.Bond, State.Energy, State.Fullness, CareCaption);
        }
    }
}
