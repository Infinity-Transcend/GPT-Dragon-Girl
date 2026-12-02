using System;
using System.Linq;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed class SceneBeat
    {
        internal readonly string Name, Line;
        internal readonly int Milliseconds;
        internal SceneBeat(string name, string line, int ms)
        { Name = name; Line = line; Milliseconds = ms; }
    }

    internal sealed partial class ActionScene
    {
        internal readonly string Key, Shelf, Title, Invitation;
        internal static readonly string[] Shelves = { "桌边奇遇", "巧手作坊", "桌角剧场", "亲昵片刻" };
        internal readonly string[] Requests;
        internal readonly SceneBeat[] Beats;

        ActionScene(string key, string shelf, string title, string invitation, string requests, params SceneBeat[] beats)
        { Key = key; Shelf = shelf; Title = title; Invitation = invitation; Requests = requests.Split('|'); Beats = beats; }

        internal string Art(int stage) { return "scene-" + Key + "-" + stage; }

        internal static readonly ActionScene[] All = {
            new ActionScene("sleeve","亲昵片刻","借你袖角","要是你正好有空，袖角可以借给我一小会儿吗？","撒个娇|撒娇|蹭蹭|蹭蹭我|靠近一点|借你袖角",
                new SceneBeat("探身","袖口这里空着呢。我可以挨过来一点吗？",2100),
                new SceneBeat("轻蹭","嗯……软软的。就借我蹭一下，一下半也行。",2400),
                new SceneBeat("安心","好啦，袖角还给你。那一点点暖和，我可带走了。",2650)),
            new ActionScene("bouquet","亲昵片刻","花藏心事","手背到身后啦。猜猜今天藏了什么？","送我花|送花给我|害羞一下|腼腆一点|花藏心事",
                new SceneBeat("背花","先闭一下眼。唔，听见花叶响也请装作没听见。",2150),
                new SceneBeat("偷看","花束有这么高，应该挡得住我的脸红吧……",2300),
                new SceneBeat("递花","给你。挑花的时候，第一眼就觉得这束该放你手里。",2600)),
            new ActionScene("heart","亲昵片刻","尾尖比心","看我的尾巴尖，那里藏着一颗不肯睡的小星星。","比个心|比心|卖个萌|卖萌|给我比心|尾尖比心",
                new SceneBeat("寻星","咦？尾巴上挂了一颗小星星。你替我看好它。",2050),
                new SceneBeat("接星","一、二……接住啦！再借我两根手指。",1950),
                new SceneBeat("比心","这么一弯就成心形了。中间最亮的位置留给你。",2600)),
            new ActionScene("pillow","亲昵片刻","月牙抱枕","我来示范月牙抱枕的三种用法，你负责看好尾巴。","抱抱枕头|抱抱枕|抱枕打滚|抱枕小憩|月牙抱枕",
                new SceneBeat("抱住","月牙的弯刚好够我抱住。你摸摸看，有没有太阳味？",2150),
                new SceneBeat("歪倒","欸，尾巴也挤上来了……那就一起往软的那边倒。",2100),
                new SceneBeat("枕着","这一角借你。我在这里眯一小会儿，听你翻书。",2800)),
            new ActionScene("pinwheel","巧手作坊","借一口风","紫色那片叶子转回来时，你喊停，我来数圈。","吹风车|吹个风车|陪我吹风车|玩风车|转风车|借一口风",
                new SceneBeat("认颜色","记住薄荷绿这一片。准备好了吗？",2400),
                new SceneBeat("轻轻吹","呼——一圈，两圈……唔，刚才数到哪儿了？",2800),
                new SceneBeat("换你吹","给你拿着。这回你吹，我认真数。",3200)),
            new ActionScene("ribbon","桌角剧场","把晚霞系成结","我有一条两面颜色不同的缎带，转起来才看得到。","跳个舞|跳支舞|跳一支舞|跳舞|跳缎带舞|跳一支缎带舞|挥彩带|把晚霞系成结",
                new SceneBeat("拾起缎带","尾巴先让一让。上回就是在这儿打的结。",2400),
                new SceneBeat("挽出圆弧","你看，紫色翻过去，就是一小截晚霞。",2700),
                new SceneBeat("收势谢幕","跳完啦。刚才那个圆，正好圈住你坐的位置。",3200)),
            new ActionScene("puppet","桌角剧场","蛙王来做客","我袖子里有位客人，坚持说自己住的是王宫。","逗我笑|演个手偶戏|玩手偶|小青蛙|蛙王出来|青蛙手偶|蛙王来做客",
                new SceneBeat("露出王冠","嘘。王冠都露出来啦，它还以为自己藏得很好。",2500),
                new SceneBeat("借个嗓子","呱！朕的荷叶船，能在你桌边停靠一下吗？",2750),
                new SceneBeat("一起鞠躬","陛下说谢谢。我呢，想替它再讨一个笑。",3200)),
            new ActionScene("thimble","巧手作坊","给星星钉颗扣","有颗扣子从布上逃跑了，劳烦你替我看住它。","缝个扣子|钉扣子|补颗星星|帮我缝扣子|给星星钉颗扣",
                new SceneBeat("认扣眼","找着啦。四个小洞，像颗自带星座的星星。",2500),
                new SceneBeat("穿针脚","一来，一回……你别笑，我刚差点把自己袖子缝进去。",2800),
                new SceneBeat("试牢靠","替我轻轻扯一下？这回它肯乖乖陪你出门啦。",3300)),
            new ActionScene("shellphone","桌边奇遇","贝壳来电","我捡到两只像小听筒的贝壳，要不要接个电话？","听海|接贝壳电话|打个贝壳电话|听听贝壳|贝壳来电",
                new SceneBeat("挑听筒","左边这只给你。试试，喂——小小声也听得见吗？",2500),
                new SceneBeat("贴耳听","咦，有细细的沙声。像有人在电话那头翻一页书。",2800),
                new SceneBeat("递给你","轮到你讲了。海风想插话的话，就让它等一等。",3300)),
            new ActionScene("rabbit","桌角剧场","帽子里有耳朵","我只准备了一顶帽子。等等，里面好像有人不同意。","变魔术|变个魔术|变兔子|变只兔子|帽子里有耳朵",
                new SceneBeat("亮空帽","请看，帽子里空空……咦，刚刚谁打了个喷嚏？",2500),
                new SceneBeat("冒耳朵","两只耳朵！出来得太早啦，我的咒语还没念。",2800),
                new SceneBeat("抱谢幕","今天的魔术师是它，我负责抱好。你给它拍拍手吧。",3300)),
            new ActionScene("dumpling","巧手作坊","兔包先吃哪只","案上这团面和我的龙角长得挺像，来捏个更像兔子的。","捏兔包|蒸兔子包|做兔子包|捏个包子|兔包先吃哪只",
                new SceneBeat("揉面团","搓圆了。你替我挑挑，哪一边比较像兔子的脸？",2500),
                new SceneBeat("捏长耳","这只耳朵比另一只长……它一定是专门往你那边听的。",2800),
                new SceneBeat("端小笼","出笼啦。长耳朵的那只归你，小心，还热乎。",3300)),
            new ActionScene("teacups","桌边奇遇","尾巴接住了","三只茶杯想比一比谁站得高。我有点担心最后那只。","叠茶杯|接住茶杯|叠杯子|变个叠杯戏法|尾巴接住了",
                new SceneBeat("垫杯碟","第一只站稳了。你帮我看着点桌沿，好吗？",2500),
                new SceneBeat("扶险塔","欸？等等等等，中间那只怎么往旁边歪啦！",2800),
                new SceneBeat("尾尖托","接住了！两只手一条尾巴，今天正好够用。",3300)),
            new ActionScene("marionette","桌角剧场","小木龙学鞠躬","这条小木龙说，上台之前要先认识坐第一排的你。","演木偶戏|玩小木龙|让小木龙跳舞|提线木偶戏|小木龙学鞠躬",
                new SceneBeat("理银线","这根管爪子，那根管翅膀。糟糕，尾巴那根缠住我了。",2500),
                new SceneBeat("蹦两步","一、二，跳！它的第一步跳得比我第一次飞还远。",2800),
                new SceneBeat("齐弯腰","一起说谢谢。一、二——它弯腰，我也弯腰。",3300)),
            new ActionScene("compass","桌边奇遇","罗盘偏心了","这枚罗盘一挨近我的发夹就转圈。陪我做个实验？","看罗盘|玩罗盘|找方向|试试指南针|罗盘偏心了",
                new SceneBeat("开铜盖","先把盖子打开。小针在找北，我先忍住别凑太近。",2500),
                new SceneBeat("跟针转","刚刚还朝着那边呢！嗯，发夹果然得离远一点。",2800),
                new SceneBeat("指归处","现在找到北啦。可我想去的是你那边，我认得。",3300)),
            new ActionScene("lullaby","桌边奇遇","八音盒的晚安","我把发条留了三圈，这首小曲等你来了才开始。","听八音盒|转八音盒|开音乐盒|演晚安曲|八音盒的晚安",
                new SceneBeat("上发条","一圈、两圈……第三圈得慢点，它有点怕痒。",2500),
                new SceneBeat("启盒盖","看，那枚小月亮开始转了。你觉得它第几圈会看见我们？",2800),
                new SceneBeat("听尾音","最后一个音慢慢落下来了。还想听的话，我们就再拧一圈。",3300)),
            new ActionScene("paperboat","巧手作坊","掌心小渡口","给我一张蓝纸就行。今天的渡口，借你的手掌停靠。","折纸船|折只小船|做纸船|折一只纸船|掌心小渡口",
                new SceneBeat("对纸角","两个角碰个面。好，这条折痕就当作我们的河。",2500),
                new SceneBeat("捏船舷","两边撑开一点……你看，它自己站住了。",2800),
                new SceneBeat("请登船","小船靠岸。第一张船票送你，船长的位置也给你留着。",3300))
        };

        internal static ActionScene[] ForForm(bool mature) { return mature ? MatureEdition.Scenes : All; }
        internal static ActionScene Find(string key, bool mature=false) { return Array.Find(ForForm(mature), scene => scene.Key == key); }
        static readonly string[] Prefixes = {"可以给我","能不能","可不可以","可以","能","请你","给我","请","来个"};
        internal static ActionScene Requested(string message, string name = PetState.DefaultName, bool mature=false)
        {
            string s = message.Trim().TrimEnd('？','?','！','!','。','呀','啊','吧','嘛','～','~','吗','呢');
            if (s.StartsWith(name+"，",StringComparison.Ordinal) || s.StartsWith(name+",",StringComparison.Ordinal)) s=s.Substring(name.Length+1).TrimStart();
            string prefix;
            while ((prefix = Array.Find(Prefixes, p => s.StartsWith(p,StringComparison.Ordinal))) != null)
                s = s.Substring(prefix.Length).TrimStart();
            return Array.Find(ForForm(mature), scene => scene.Title==s || scene.Requests.Contains(s));
        }
    }

    public sealed partial class Companion
    {
        DispatcherTimer sceneClock;
        internal ActionScene CurrentScene { get; private set; }
        internal int SceneStage { get; private set; }
        internal bool SceneRunning { get { return CurrentScene != null; } }
        bool presentingScene;
        internal event Action<ActionScene,int> SceneChanged;

        internal string PlayRequestedScene(string message)
        {
            var scene = ActionScene.Requested(message,PetName,State.MatureForm);
            if (scene == null) {
                string key=DragonVoice.RequestedGesture(message ?? "");
                if(key==null || (!DailyAction.ByKey.ContainsKey(key) && !Pastime.Has(key))) return null;
                voice.CloseStory();
                if(State.Sleeping) return "我先把这个动作记下啦。睡醒再做给你看。";
                if(FocusStatus!="idle") return "等这一段专注结束，我再做给你看。";
                return PerformGesture(key);
            }
            voice.CloseStory();
            return PlayScene(scene);
        }

        // A quick model reply can arrive between the first and second illustration.
        void ChatPose(string line,string pose)
        {
            if (pet != null && !State.Quiet && !State.Sleeping && FocusStatus=="idle" &&
                !SceneRunning && !pet.DisplaysScenePose && !pet.DisplaysWeatherGesture)
                pet.Say(line,pose);
        }

        internal string PlayScene(ActionScene scene)
        {
            if (scene == null) return "";
            InterruptScene();
            if (State.Sleeping) return "她抱着月牙枕睡着了。等她醒来，再一起演这出小戏。";
            if (FocusStatus != "idle") return "这出小戏给你留着。等专注结束，我就演给你看。";
            scene = ActionScene.Find(scene.Key,State.MatureForm);
            CurrentScene = scene; SceneStage = 0;
            if (sceneClock == null) {
                sceneClock = new DispatcherTimer(DispatcherPriority.Normal);
                sceneClock.Tick += delegate { AdvanceScene(); };
            }
            PresentSceneBeat();
            return scene.Beats[0].Line;
        }

        void PresentSceneBeat()
        {
            var scene = CurrentScene;
            var beat = scene.Beats[SceneStage];
            presentingScene = true;
            try { if (pet != null) pet.Say(beat.Line,scene.Art(SceneStage)); }
            finally { presentingScene = false; }
            sceneClock.Interval = TimeSpan.FromMilliseconds(beat.Milliseconds);
            sceneClock.Start();
            PublishScene(scene,SceneStage);
        }

        internal void RefreshSceneForm()
        {
            if(CurrentScene==null) return;
            CurrentScene=ActionScene.Find(CurrentScene.Key,State.MatureForm);
            presentingScene=true;
            try { if(pet!=null) pet.Say(CurrentScene.Beats[SceneStage].Line,CurrentScene.Art(SceneStage)); }
            finally { presentingScene=false; }
            PublishScene(CurrentScene,SceneStage);
        }

        internal void AdvanceScene()
        {
            if (sceneClock != null) sceneClock.Stop();
            if (CurrentScene == null) return;
            if (quitting || State.Sleeping || FocusStatus != "idle" ||
                SceneStage + 1 >= CurrentScene.Beats.Length) { InterruptScene(); return; }
            SceneStage++;
            PresentSceneBeat();
        }

        void PublishScene(ActionScene scene,int stage)
        {
            var changed = SceneChanged;
            if (changed != null) changed(scene,stage);
        }

        internal void InterruptScene()
        {
            if (presentingScene || CurrentScene == null) return;
            var ended = CurrentScene;
            CurrentScene = null;
            if (sceneClock != null) sceneClock.Stop();
            if (pet != null) pet.FinishScenePose();
            PublishScene(ended,-1);
        }
    }
}
