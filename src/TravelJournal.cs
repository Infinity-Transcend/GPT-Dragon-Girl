using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Lunaria
{
    internal sealed class Postcard
    {
        internal readonly string Key, Choice, Title, Message, Pose;

        internal Postcard(string key, string choice, string title, string message, string pose)
        {
            Key = key; Choice = choice; Title = title; Message = message; Pose = pose;
        }
    }

    internal sealed class TravelRoute
    {
        internal readonly string Name, Scene, Place, Invitation;
        internal readonly Postcard[] Cards;

        private TravelRoute(string name, string scene, string place, string invitation, params Postcard[] cards)
        {
            Name = name; Scene = scene; Place = place; Invitation = invitation; Cards = cards;
        }

        internal static readonly TravelRoute[] All = {
            new TravelRoute("杏雨修伞铺","journey-awning","杏花溪东埠头","雨把柜台前的石板磨得透亮。门上写着「先试伞再付钱」，师傅倒扣着三只茶碗，等我们挑份活计。",
                new Postcard("apricotparasol","替纸伞补一瓣杏花","只在雨里开","旧伞上正好缺一瓣花。你剪了五张纸，试到最小那张才贴得服帖。我撑伞去门口走一圈，回来时才发现，我们把一瓣真杏花也带回来了。","rain"),
                new Postcard("bamboorib","给竹伞骨缠线","第十二根伞骨","我们一人捏住伞骨的一头，线头藏进第十二圈。师傅让你亲手推开试试。啪的一声，伞骨全撑圆了；我缩了下脖子，你笑得手里的线轴滚了半桌。","origami"),
                new Postcard("eavescup","听接雨盏敲拍子","差点错过的合拍","瓦檐下挂着一只青釉盏。你挪半寸，我挪半寸，两滴水终于前后脚落进盏心。我们正要拍手，屋檐上的猫甩了甩爪子，给这支二重奏加了一串尾音。","bell")),
            new TravelRoute("盐田镜湖","journey-salt","白汀盐堤","盐工给我们两双草鞋，说湖水浅得只够藏住脚背，却能装下一整个傍晚。岸边有晶簇、平底小船和一面旧镜子。",
                new Postcard("saltrose","给盐晶描个轮廓","不会凋谢的粉花","这朵粉红的盐晶一直长在堤边。你把纸撑得平平的，我照着它画了七个尖。回头再数才看清，第八个尖原来是我的龙角倒映在水里。","sketch"),
                new Postcard("shallowskiff","撑船穿过两块云","船底的晚霞","篙尖一落，倒着的云就开了道口。轮到你撑船时，我把尾巴规规矩矩收上船沿。原来水上的第三道波纹一直是我画的，难怪船夫笑。","map"),
                new Postcard("cloudmirror","拿小圆镜借一朵云","一朵云的两面","你把镜子递到我下巴底下，说现在有三片天。头顶一片，盐湖一片，手心一片。最后那朵云飘走时，镜子里留下你凑过来看我的眼睛。","peek")),
            new TravelRoute("旧钟塔报时房","journey-clocktower","铜雀坡顶","楼梯最后一级比前面矮半寸。我们一起绊了一下，又一起被齿轮声逗笑了。钟匠从放大镜后探头，请我们帮忙试试午钟。",
                new Postcard("brasscog","找回齿轮跳掉的一格","慢了一粒芝麻","钟匠在铜轮上点了一粒芝麻，要我们盯住它。转到第三圈芝麻不见了，罪魁祸首是只落在窗台的麻雀。亏得你记住了那道小划痕，我们还是对准了刻线。","think"),
                new Postcard("clockbird","教铜雀叫午餐铃","先吃饭的那一声","铜雀本来只会咕一声。你把窗缝推开，我轻轻转动发条，楼下正好响起午饭摊的碗筷声。它跟着啾了两下，新学的午钟传下去，整条街都笑了。","bell"),
                new Postcard("bellpull","两个人拉一次钟绳","余音在鞋底","钟绳比我的手臂还粗。你喊一二，我在第三拍把尾巴也搭了上去。钟响过后，我们扶着窗框数了好久，最后一下竟是隔壁面包房出炉的铃。","cheer")),
            new TravelRoute("石榴染坊","journey-dyeworks","红渠南街","晒布绳把院子分成一条条窄巷，白布进去，出来就换了颜色。染娘给我们围上旧围裙，让我们从案上挑一样试试。",
                new Postcard("redseeds","替染娘剥一碗石榴","最红的那粒","染锅收下的是果皮，红得透亮的籽归剥果子的人。我把最大的一粒放在你碟边。你又推回来一半石榴，围裙上那枚红指印也不知道该算谁的了。","picnic"),
                new Postcard("tiedyepatch","给小方巾扎个结","打开以后才知道","橡皮筋绕过的地方能留白。你捏一个角，我多绕了一圈，打开后白纹正好绕成一只弯着尾巴的龙。染娘要我们再做一条，我们对着看了半天，谁也想不起那个结怎么打。","origami"),
                new Postcard("coralribbon","替晾干的缎带找失主","风替我们系的结","一条珊瑚色缎带被风吹得挂上我的角。你踮起脚替我解时，它还轻轻缠了一下你的手腕。我们挂回晾绳，特地打了个活结，好叫风下次来借。","curtsy")),
            new TravelRoute("极光雪驿","journey-polarpost","北岬冻河湾","驿站的窗纸透着蜂蜜色的灯，门外的雪橇还盖着邮布。值夜人把手指放到唇边，今晚第一缕极光正越过屋脊。",
                new Postcard("auroravial","让绿光穿过玻璃瓶","空瓶里亮了一下","瓶子当然兜不住天上的光。你却想到把瓶底对准冰面，于是我从这头看见一条绿丝带穿过瓶口。等天光退下去，瓶子还空着，我们已经有了不同的答案。","telescope"),
                new Postcard("mailsled","给末班邮橇搭把手","雪地上的回执","你按着箱盖，我拿绑带多绕一圈，怕手套厚得摸不出松紧。雪橇出发后，递信人回头举起一只手。雪地里两条橇痕中间，印着我送别时偷偷踩的一颗星。","letter"),
                new Postcard("polarfan","用星图扇认一颗星","扇骨间的北方","值夜人的折扇一展开，北边的星就齐了。你举扇，我把它转到与屋檐平行，最亮那颗恰好卡在扇骨之间。等手冻得举不动，我们把扇面画进了这张卡。","map")),
            new TravelRoute("玻璃鸟乐坊", "journey-musicbox", "斜阳坡十三号", "师傅正在修最后一只玻璃鸟，桌上摊着铜滚筒和音叉。你想替它找回哪种声音？",
                new Postcard("songbarrel","转一圈铜滚筒","漏掉的一拍","滚筒转过我们面前，第三拍却空了。你敲一下杯沿，我跟着把角尖轻轻碰在木桌上。录完才听见，还有一声我没忍住的笑。那一拍就留着吧。","violin"),
                new Postcard("glassbird","为玻璃鸟调音","蓝色的高音","你捧稳玻璃鸟，我用指腹温热它的小翅膀。它唱出的第一个音像蓝莓落进碟子。师傅问这是什么调，我们异口同声说，是点心调。","bell"),
                new Postcard("tuningfork","听余音走远","最后听见的人","你先听，我后听，谁都舍不得把音叉放下。等屋里彻底静下来，窗外有人给自行车打了一声铃。我们一起把那一下也抄进谱子。","write")),
            new TravelRoute("云帆渡口", "journey-cloudport", "南风浮岛", "摆渡员把缆绳系在一棵很有耐心的松树上。我想和你飞一小段，也想在这里慢慢看云。",
                new Postcard("cloudballoon","乘一程小气球","袖口上的浮岛","气球升过树梢，你的袖口沾上一点松花粉。小岛渐渐缩成一颗绿纽扣，我低头一看，咦，那颗纽扣好像落到你身上啦。","map"),
                new Postcard("windpennant","给风旗打个结","会转身的小鱼","我们把碎绸剪成鱼形，迎风一挂，它就掉头追起自己的尾巴。你在旗杆上画了朵小花。现在每当风向转南，小鱼就像凑过去闻它。","origami"),
                new Postcard("cloudcompass","借用云上罗盘","指针偏心","这枚罗盘总是偏向装着三明治的口袋。我想了半天才明白，原来你把铁饭盒和地图叠在了一起。于是今天的目的地很明确，先去吃午饭。","picnic")),
            new TravelRoute("萤桥浅湾", "journey-firefly", "夏芦溪口", "小船靠着桥墩，芦苇丛里一闪一闪。船夫说今晚的路很容易认，只要和身边的人一起数到三。",
                new Postcard("leafspark","数一数芦叶上的灯","数到第三颗","我从左边开始数，你从右边开始数。数到第三颗，我们的手指差点碰在一起。萤火虫倒很识趣，先飞走一步，让那个亮点留在我心里。","peek"),
                new Postcard("willowoar","一起划过石桥","水写的名字","船桨在水里划出一道弯，你说像我名字里的某一笔。我把下一笔让给你。写到桥另一头，名字早被水收起来了，我们俩却都认得。","sketch"),
                new Postcard("lilylamp","送莲灯靠岸","倒着长的星星","莲灯漂进一团倒影里，水草托着它，好像水底长出了一颗星。你用船桨轻轻拨开一片叶，它便顺着那条细细的银路回到了岸边。","lantern")),
            new TravelRoute("山顶天文台", "journey-observatory", "云杉山顶", "我把圆顶转开了一条缝。你想看远一点，还是在这里多待一会儿？",
                new Postcard("saturn", "借她的望远镜", "倾斜的光环", "给你：今晚我第一次把望远镜让给别人这么久。你喊我看土星的时候，眼睛也亮得像两颗小卫星。图上的小耳朵是光环，不许擦掉。", "telescope"),
                new Postcard("lamplight", "一起点亮下山的灯", "留给归人的灯", "给你：从山脚回头看，天文台只剩一个小小的金点。你说那是我们刚点起的灯。我悄悄把星图上的这里，也涂成了金色。", "lantern"),
                new Postcard("staratlas", "替一组星星取名", "两把歪勺子", "我们各凭记忆给星星连线，画出来竟是两把歪勺子。我把它们描进小地图。往后迷路时，只要抬头找我们的厨房就好了。", "map")),
            new TravelRoute("风铃花园", "journey-garden", "雾溪南岸", "刚下过雨，木桥两头都有好东西。伞可以再朝你那边倾一点。",
                new Postcard("bluebell", "沿着花香走", "一朵倒扣的小钟", "给你：我等了好久，风铃花也没有响。后来你弯腰闻花，背包上的钥匙轻轻碰了一下。好吧，就把那个声音当作花的回信。", "flower"),
                new Postcard("puddle", "绕去桥边听雨", "桥上有两片天空", "给你：桥上的天空是灰的，桥下的天空被锦鲤搅成了金色。我们蹲着等水面变平，连我的尾巴尖都乖乖待了半分钟。", "rain"),
                new Postcard("sprout", "给窗下的苗浇水", "一张叶子的借条", "花匠把空花盆借给我们，说发了芽再还。你扶着小苗，我把壶嘴凑到泥土边。借条上按了一个指印和一个小爪印，两个都有点歪。", "water")),
            new TravelRoute("月光邮局", "journey-postoffice", "槭树街七号", "末班邮车还没走。柜台上有一叠银纸，抽屉里有一封写给我们的信。",
                new Postcard("papercrane", "折一只送信的鹤", "邮戳盖在翅膀上", "给你：纸鹤的两只翅膀一高一低，飞起来总是绕圈。我本来想给它重折，你说这样它就认得回来的路。我想也是。", "origami"),
                new Postcard("envelope", "拆开那封来信", "没有落款的回信", "给你：信里只有一句「下次路过，请进来喝茶」。我们问是谁寄的，邮局的猫把爪子盖在信封上。好大的一个梅花邮戳。", "letter"),
                new Postcard("stamp", "印一枚胡萝卜邮戳", "会眨眼的月亮", "刻到第三刀，月亮上多了一道小口子。你把它说成笑眼。我蘸了点紫墨，在自己手背上盖了第一枚，挥手时它就冲你眨眼。", "sketch")),
            new TravelRoute("潮汐灯塔", "journey-lighthouse", "薄荷海岬", "守塔人把门钥匙搁在贝壳里。退潮还要一会儿，我们先听浪，还是去看看灯？",
                new Postcard("lens", "擦亮旋转的镜片", "海面上的逗号", "你转手柄，我擦镜片，每转一圈，海上就多一个慢悠悠的亮逗号。一条小船也闪了两下灯。守塔人说那是早安，我挥翅膀回了三个。", "lantern"),
                new Postcard("tidemap", "描一张潮池地图", "寄居蟹改过的地图", "我描下石头的位置，你替潮池取名。墨迹还湿，中央的小岛忽然长出八条腿，背着房子爬走了。地图上那个问号请保留，明天再来找它。", "map"),
                new Postcard("seabread", "把面包带到礁石上", "两份海风早餐", "面包被海风吹得有点凉，你把最软的那一半掰给我。我用围巾护着两只杯子，等浪拍一下石头，我们就碰一下杯。", "picnic")),
            new TravelRoute("银杏小站", "journey-station", "谷线第三站台", "开往山里的慢车要停十二分钟。椅背靠着写生板，站长还在找他的发车铃。",
                new Postcard("platformbell", "替站长摇一次铃", "迟半拍的站台", "第一声铃响，山谷学得有模有样；第二声响，连树上的乌鸦都答了一句。车开走后你还在笑，我把回声的那半拍也写进车票了。", "bell"),
                new Postcard("ticket", "拓印一张叶子车票", "只去秋天的车票", "我把银杏叶垫在纸下面，你拿铅笔轻轻擦。每一根叶脉都变成细轨道。背面目的地那栏留给你，下回想去哪儿，就写在哪儿。", "sketch"),
                new Postcard("sharedscarf", "在长椅上分一条围巾", "站台上的两截流苏", "围巾一头搭着你，一头搭着我。火车过站，流苏被风吹到一块儿。我悄悄把这个结留下来，回程一摸口袋就知道你来过。", "scarf")),
            new TravelRoute("雪松汤屋", "journey-snowhouse", "雾白山口", "木廊的雪只扫开了两个人的宽度。我把靴子放在炉边了，给你也留了一双干拖鞋。",
                new Postcard("steam", "给雾窗画幅像", "留在雾上的龙角", "窗上一层白雾。我用指尖给你画了眼睛，你给我添了一对比屋檐还宽的龙角。画像慢慢化成水珠时，我们正好笑得一样。", "sketch"),
                new Postcard("cedar", "把雪从松枝上托下来", "明年春天见", "弯到窗边的小松枝终于抖掉了雪。你用手心的温度焐了焐松针，我把松果埋回树下。给春天的小纸条就藏在这儿了。", "water"),
                new Postcard("teasteam", "在廊下分一壶热茶", "从杯口升起的小云", "你的茶清，我的茶浓，兑在一起刚好。门外的雪静悄悄，我们轮流用手捧住壶肚，让最后一杯茶多暖了一会儿。", "tea")),
            new TravelRoute("琉璃夜市", "journey-market", "橘灯河埠", "水面上的灯比岸上的多一倍。摊主把热糖浆搅开了，隔壁炉子里还有没出炉的小玩意儿。",
                new Postcard("glassbell", "选一颗玻璃铃", "装着小雨声的铃", "老师傅给每个铃都藏了不同的声音。你挑的那枚很轻，晃一下，像一滴雨落在空罐里。我把它系在包上，走三步就想起你一次。", "bell"),
                new Postcard("glazestar", "蘸一串橘皮糖", "一颗酸星星", "糖葫芦圆滚滚，只有你捏的那颗长了五个角。第一口是酸的，第二口很甜。我把竹签洗干净收着，下次还要用它串你的手艺。", "bake"),
                new Postcard("nightportrait", "画一幅河灯速写", "留白的那盏灯", "最后一盏灯刚要画上，河里一阵风把它吹远了。你说把纸留下那一小块白，等它漂回来。我照做了，这幅夜景便有了一个约定。", "sketch")),
            new TravelRoute("浮叶书舟", "journey-bookboat", "青苇旧河道", "书店拴在柳树下。老板把长篙递给我们，说今天的午休可以顺水漂到桥洞那儿。",
                new Postcard("bookmark", "替旧书夹一枚柳叶", "借阅期是一整个夏天", "那本诗集总在同一页合上。你挑了最软的柳叶当书签，我在旁边写下今天的水声。下一个人读到这一页，也能在船头坐一会儿。", "letter"),
                new Postcard("ducklunch", "在船头摊开午餐布", "摇晃的餐桌", "桥洞里飘出一群鸭子，面包片在摇晃的桌上碰成一排。你扶住我的汤碗，我给你剥好一只橘子。河水替我们慢慢收拾了影子。", "picnic"),
                new Postcard("foldboat", "折一只试水的纸船", "很小很小的领航员", "纸船在我们前面绕开菱叶，像一只认路的小鼻子。靠岸时你把它捞回来晾干。它今天带过一整艘书，也算有过一次了不起的航行。", "origami"))
        };

        internal static TravelRoute Find(string key)
        {
            foreach (var route in All)
                foreach (var card in route.Cards)
                    if (card.Key == key) return route;
            return null;
        }

        internal static bool HasPostcard(string key) { return Find(key) != null; }
    }

    internal sealed class TravelTrail
    {
        internal readonly string Name, Keepsake;
        internal readonly string[] Stops;

        private TravelTrail(string name, string keepsake, params string[] stops)
        {
            Name = name; Keepsake = keepsake; Stops = stops;
        }

        internal static readonly TravelTrail[] All = {
            new TravelTrail("修伞铺寄出的包裹","竹骨上缠过我们的线，方巾上留着我们的结。邮橇出发前，我往包裹里塞了张纸条：下一场雨来时，撑开伞的人也能看见一小片晴天。","bamboorib","tiedyepatch","mailsled"),
            new TravelTrail("给天空收个尾音","盐湖的小镜子记下暮色，钟塔的铜雀借来一声啾，雪驿的瓶口接过绿光。我把三个时刻写在同一行，读出来刚好够我们从天亮聊到天黑。","cloudmirror","clockbird","auroravial"),
            new TravelTrail("从灯芯到星光", "把玻璃鸟的第一声、云港的第一缕风和湾里的第三颗光夹进同一张信纸。这首曲子有了声音、呼吸和一盏回家的灯。", "glassbird", "windpennant", "leafspark"),
            new TravelTrail("替远方留一盏灯", "那晚把三张卡并排放好，山顶的一点金、海上的一道白，还有故意留空的河灯，亮得恰好够两个人读完一封信。", "lamplight", "lens", "nightportrait"),
            new TravelTrail("把春天借给冬天", "小苗、雪下的松果、夹在书里的柳叶，我们把三样不同季节的绿色晒在一张纸上。现在翻到冬天那一页，也能摸到春天。", "sprout", "cedar", "bookmark"),
            new TravelTrail("铃声去哪里了", "我们把站台上的回声、河埠的一滴雨和玻璃壶里的轻响接起来，哼出一支小曲。等你下次来，我摇铃，你敲杯沿。", "platformbell", "glassbell", "teasteam"),
            new TravelTrail("纸的旅行", "我们从一方邮戳出发，坐上叶脉画成的慢车，最后由一只纸船送回家。我把三张车船票夹在一起，留给我们下次出门。", "stamp", "ticket", "foldboat")
        };

        internal string Next(ICollection<string> album)
        {
            return Array.Find(Stops, key => !album.Contains(key));
        }
    }

    public sealed partial class Companion
    {
        internal void CollectPostcard(Postcard card)
        {
            if (!State.Postcards.Contains(card.Key)) {
                State.Postcards.Add(card.Key);
                Save();
            }
            if (pet != null && !State.Sleeping && FocusStatus == "idle") PerformGesture(card.Pose);
        }
    }

    public partial class StudioWindow
    {
        private StackPanel TravelPage() { return new TravelView(app); }

        private sealed class TravelView : StackPanel
        {
            private enum AlbumView { Here, Saved, Trails }

            private readonly Companion app;
            private readonly UniformGrid destinations = new UniformGrid { Columns = 4, Margin = new Thickness(-3, 0, -3, 8) };
            private readonly UniformGrid album = new UniformGrid { Columns = 3, Margin = new Thickness(-3, 3, -3, 0) };
            private readonly StackPanel trailList = new StackPanel();
            private readonly StackPanel writing = new StackPanel();
            private readonly WrapPanel filters = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            private readonly Image landscape = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
            private readonly TextBlock address = Label("", 12, "#F1DECD", true);
            private readonly TextBlock destination = Label("", 31, "#FFFFFF", true);
            private readonly TextBlock totals = Label("", 12, Muted);
            private readonly TextBlock empty = Label("寄出第一张明信片后，就能在这里重读。", 13, Muted);
            private TravelRoute route;
            private Postcard reading;
            private AlbumView view;

            internal TravelView(Companion app)
            {
                this.app = app;
                Children.Add(destinations);
                foreach (TravelRoute place in TravelRoute.All) {
                    var tab = ButtonShell(place.Name, false);
                    tab.Tag = place;
                    tab.Margin = new Thickness(3, 0, 3, 5);
                    tab.Click += delegate { Open(place, null, false); };
                    destinations.Children.Add(tab);
                }
                destinations.SizeChanged += delegate {
                    destinations.Columns = destinations.ActualWidth < 420 ? 3 : 4;
                };
                var hero = new Grid { ClipToBounds = true, Height = 202 };
                RenderOptions.SetBitmapScalingMode(landscape, BitmapScalingMode.HighQuality);
                hero.Children.Add(landscape);
                hero.Children.Add(new Border { Background = new LinearGradientBrush(
                    Color.FromArgb(203, 28, 23, 38), Color.FromArgb(0, 32, 27, 42), 0) });
                var overlay = new StackPanel { Margin = new Thickness(24, 0, 12, 20), VerticalAlignment = VerticalAlignment.Bottom };
                overlay.Children.Add(address); overlay.Children.Add(destination);
                hero.Children.Add(overlay);
                Children.Add(FrameHero(hero));
                var sheet = Card(writing);
                sheet.Margin = new Thickness(0, 10, 0, 16);
                Children.Add(sheet);
                Children.Add(Section("明信片收藏", totals));
                Children.Add(filters);
                AddFilter("本站明信片", AlbumView.Here);
                AddFilter("全部收藏", AlbumView.Saved);
                AddFilter("联程小笺", AlbumView.Trails);
                Children.Add(album);
                album.SizeChanged += delegate { album.Columns = album.ActualWidth < 520 ? 2 : 3; };
                empty.Margin = new Thickness(2, 9, 0, 3);
                Children.Add(empty);
                Children.Add(trailList);
                Open(TravelRoute.Find(app.State.Postcards.LastOrDefault()) ?? TravelRoute.Find("lens"), null, false);
            }

            private void AddFilter(string name, AlbumView mode)
            {
                var button = Pill(name, delegate { view = mode; DrawAlbum(); }, false);
                button.Tag = mode; filters.Children.Add(button);
            }

            private static void SelectTab(Button tab, bool active)
            {
                tab.Background = Brush(active ? "#E7DDF0" : "#FFFFFF");
                tab.Foreground = TextBrush(active ? "#58406C" : Muted);
                tab.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }

            private void Open(TravelRoute place, Postcard card, bool scroll)
            {
                route = place; reading = card;
                landscape.Source = app.Art(place.Scene);
                int found = place.Cards.Count(c => app.State.Postcards.Contains(c.Key));
                address.Text = place.Place + "   ·   已寄出 " + found + " / " + place.Cards.Length;
                destination.Text = place.Name;
                foreach (Button tab in destinations.Children) SelectTab(tab, tab.Tag == place);
                writing.Children.Clear();
                if (card == null) {
                    var invite = Label(place.Invitation, 16, Ink);
                    invite.TextWrapping = TextWrapping.Wrap; writing.Children.Add(invite);
                    var choices = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
                    writing.Children.Add(choices);
                    foreach (Postcard option in place.Cards) {
                        choices.Children.Add(Pill(option.Choice, delegate {
                            bool first=!app.State.Postcards.Contains(option.Key);
                            app.CollectPostcard(option);
                            Open(place, option, false);
                            if(first) Enlarge(place,option);
                        }, false));
                    }
                } else {
                    writing.Children.Add(Section(card.Title, "已收入收藏"));
                    var message = Label(card.Message, 15, Ink);
                    message.Margin = new Thickness(0, 9, 0, 7);
                    message.LineHeight = 25; message.TextWrapping = TextWrapping.Wrap;
                    var letter = new DockPanel();
                    var stamp = Postmark(card, 66);
                    stamp.Margin = new Thickness(12, 7, 2, 8);
                    DockPanel.SetDock(stamp, Dock.Right); letter.Children.Add(stamp);
                    letter.Children.Add(message); writing.Children.Add(letter);
                    var footer = new DockPanel();
                    var signed = app.NameLabel(Label("", 13, Accent, true),"{0}　手书");
                    DockPanel.SetDock(signed, Dock.Right); footer.Children.Add(signed);
                    var actions = new WrapPanel();
                    actions.Children.Add(Pill("放大明信片", delegate {Enlarge(place,card);}, true));
                    actions.Children.Add(Pill("再逛一处", delegate { Open(place, null, false); }, false));
                    var trail = Array.Find(TravelTrail.All, t => Array.IndexOf(t.Stops, card.Key) >= 0);
                    if (trail != null) {
                        string next = trail.Next(app.State.Postcards);
                        if (next != null) {
                            TravelRoute onward = TravelRoute.Find(next);
                            actions.Children.Add(Pill("联程 · " + onward.Name, delegate {
                                view = AlbumView.Trails; Open(onward, null, true);
                            }, false));
                        } else {
                            var keepsake = TravelNote(trail.Keepsake);
                            writing.Children.Add(Section(trail.Name, "联程寄语"));
                            writing.Children.Add(keepsake);
                        }
                    }
                    footer.Children.Add(actions); writing.Children.Add(footer);
                }
                DrawAlbum();
                if (scroll && IsVisible) BringIntoView(new Rect(0, 0, 1, 1));
            }

            private static TextBlock TravelNote(string message)
            {
                var note = Label(message, 13, Muted);
                note.TextWrapping = TextWrapping.Wrap; note.LineHeight = 21;
                note.Margin = new Thickness(0, 5, 0, 6);
                return note;
            }

            private void DrawAlbum()
            {
                foreach (Button filter in filters.Children) SelectTab(filter, (AlbumView)filter.Tag == view);
                album.Children.Clear(); trailList.Children.Clear();
                empty.Visibility = Visibility.Collapsed;
                totals.Text = app.State.Postcards.Count + " / " + TravelRoute.All.Sum(p => p.Cards.Length);
                if (view == AlbumView.Trails) {
                    foreach (var trail in TravelTrail.All) AddTrail(trail);
                } else if (view == AlbumView.Saved) {
                    foreach (string key in app.State.Postcards.AsEnumerable().Reverse()) {
                        TravelRoute place = TravelRoute.Find(key);
                        if (place != null) AddCard(place, Array.Find(place.Cards, c => c.Key == key));
                    }
                    empty.Visibility = album.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                } else {
                    foreach (var card in route.Cards) AddCard(route, card);
                }
            }

            private FrameworkElement Postmark(Postcard card, double size)
            {
                var stamp = new Grid { Width = size, Height = size, Background = Brush("#FFFBF0"),
                    VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right,
                    RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(4) };
                var miniature = new Image { Source = app.Art("postmark-" + card.Key), Stretch = Stretch.Uniform,
                    Margin = new Thickness(3), IsHitTestVisible = false };
                RenderOptions.SetBitmapScalingMode(miniature, BitmapScalingMode.HighQuality);
                stamp.Children.Add(miniature);
                stamp.Children.Add(new System.Windows.Shapes.Rectangle { Margin = new Thickness(1.5),
                    Stroke = Brush("#A28F77"), StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 2, 2 } });
                AutomationProperties.SetName(stamp, card.Title + " · 纪念邮票");
                return stamp;
            }

            private void AddCard(TravelRoute place, Postcard card)
            {
                bool saved = app.State.Postcards.Contains(card.Key);
                var cardButton = ButtonShell(saved ? card.Title : place.Name + " · " + card.Choice, false);
                cardButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                cardButton.Padding = new Thickness(0); cardButton.Margin = new Thickness(3);
                cardButton.Background = Brushes.Transparent;
                var front = new StackPanel();
                var strip = new Grid { Height = 55, ClipToBounds = true, Background = Brush("#E8E3EA") };
                strip.Children.Add(new Image { Source = app.Art(place.Scene), Stretch = Stretch.UniformToFill,
                    Opacity = saved ? 1 : .43 });
                var mark = Postmark(card, 42);
                mark.Margin = new Thickness(0, 0, 8, 0);
                strip.Children.Add(mark);
                front.Children.Add(strip);
                var caption = Label(saved ? card.Title : card.Choice, 13, saved ? Ink : Muted, saved);
                caption.TextWrapping = TextWrapping.Wrap;
                caption.Margin = new Thickness(9, 6, 4, 1); front.Children.Add(caption);
                var placeLabel = Label(saved ? place.Name : "待发现 · " + place.Name, 11, Muted);
                placeLabel.Margin = new Thickness(9, 0, 4, 7); front.Children.Add(placeLabel);
                cardButton.Content = Frame(front, "#FFFFFF", reading == card ? "#9C81B2" : Line, 4, new Thickness(0));
                cardButton.ToolTip = saved ? "重读这张明信片" : card.Choice;
                cardButton.Click += delegate {
                    if (!saved) app.CollectPostcard(card);
                    Open(place, card, true);
                    Enlarge(place,card);
                };
                album.Children.Add(cardButton);
            }

            private void Enlarge(TravelRoute place,Postcard card)
            {
                var window=Window.GetWindow(this) as StudioWindow;
                if(window!=null && window.IsVisible) window.OpenPostcard(place,card);
            }

            private void AddTrail(TravelTrail trail)
            {
                var box = new StackPanel();
                int completed = trail.Stops.Count(app.State.Postcards.Contains);
                box.Children.Add(Section(trail.Name, completed + " / " + trail.Stops.Length));
                box.Children.Add(TravelNote(string.Join("　→　", trail.Stops.Select(key => TravelRoute.Find(key).Name))));
                string next = trail.Next(app.State.Postcards);
                if (next == null) {
                    box.Children.Add(TravelNote(trail.Keepsake));
                } else {
                    TravelRoute stop = TravelRoute.Find(next);
                    var card = Array.Find(stop.Cards, c => c.Key == next);
                    var button = Pill("去" + stop.Name + " · " + card.Choice, delegate { Open(stop, null, true); }, false);
                    button.HorizontalAlignment = HorizontalAlignment.Left;
                    box.Children.Add(button);
                }
                var frame = Card(box);
                frame.Margin = new Thickness(0, 5, 0, 2);
                trailList.Children.Add(frame);
            }
        }
    }
}
