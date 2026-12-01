using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lunaria
{
    internal sealed class StoryPath
    {
        internal readonly string Label, Ending, Postscript;
        internal StoryPath(string label, string ending, string postscript)
        {
            Label = label;
            Ending = ending;
            Postscript = postscript;
        }
    }

    internal sealed class FiresideStory
    {
        internal readonly string Title, Art, Opening;
        internal readonly StoryPath[] Paths;
        FiresideStory(string title, string art, string opening, StoryPath first, StoryPath second)
        {
            Title = title;
            Art = art;
            Opening = opening;
            Paths = new[] { first, second };
        }

        internal static readonly FiresideStory[] Shelf = {
            new FiresideStory("给沉默修个发条", "violin",
                "修琴铺收到一只不出声的八音盒。摇柄转得好好的，盒上的玻璃鸟却只是张嘴。你听见柜子深处传来很轻的一声咳嗽。我一手拿着油壶，一手举着空茶杯：先修机器，还是先听听？",
                new StoryPath("看看滚筒", "我踮脚把滚筒举到灯下。上面的钉子全都倒伏着，像一片睡倒的麦田。你认出它其实装反了。把它翻过来，玻璃鸟终于唱了一声——喵。柜子里一只猫很不服气地答了一声。", "老板把招牌改成了「也修走调」。那只猫每天来校一次音，要收半条小鱼当工钱。"),
                new StoryPath("用杯子听", "你把杯口贴在柜门上。原来一只蟋蟀住在共鸣箱里，正练习玻璃鸟的曲子，每次只敢发一个音。我们轮流转摇柄，让它把那些长长的空拍慢慢填满。", "几天后盒子自己安静了半拍。我正要拿油壶，你碰了碰我的手背。那是蟋蟀老师留给学生的独奏。")),
            new FiresideStory("被风吹错的行李", "map",
                "云港最后一趟飞艇落地，行李架只剩两件东西。一团云拴着「易碎」标签，一只茶壶贴着「切勿浇水」。失物招领的老鹤叫我们帮忙，先送哪一件？",
                new StoryPath("送云", "我抱着云，你撑着伞。每走一步它就噗地掉一小团棉絮。裁缝一看就大笑，说这是他订的枕芯。我们忙了半天，只落下一角没送回去——我的尾巴上顶着个迷你枕头。", "裁缝把那一角送给我了。现在轮到你打盹时，我的尾巴就有一份正经工作。"),
                new StoryPath("送茶壶", "壶里突然有人打喷嚏。你把盖子掀开一条缝，里面十几只小小的纸船整齐停泊着。制图师拿它们测试新画的海岸线，加水就全成了纸浆。还好我们忍住了泡茶的念头。", "回程时收到第一张港口图。图上有个弯得很奇怪的海湾，是我看地图时不小心印上去的尾巴。")),
            new FiresideStory("替月亮请一天假", "lantern",
                "月亮送来一张请假条，说它想去湖里游个泳。可月历已经印好了，今晚的天空总得挂点什么。桌上只剩一块杏仁饼和一面旧铜镜，你来排班吧。",
                new StoryPath("挂杏仁饼", "我们把饼绑上风筝。飞过屋顶时，楼下小孩抬头说今晚的月亮有点香。风筝越飞越慢，我才想起晚饭前偷掰过一口。你拿笔给月历补了四个字：提前月食。", "第二天面包铺多了一款会缺角的饼干。每袋都附一张请假条，留给需要休息的那个人。"),
                new StoryPath("挂铜镜", "云雀帮忙叼起铜镜，镜子却把整条街的灯都映上了天。游泳的月亮望着满天空的光点，小声问自己是哪个。你伸手往水里一指：那个笑得抖起来的就是。", "从那以后每逢月亮休假，镇上的人就把灯举高一点。我举灯，你负责提醒我别踮脚太久。")),
            new FiresideStory("会倒着开的花店", "flower",
                "镇上有家花店，傍晚收进花束，清晨只卖种子。今天老板说忘了给最后一封种子信写地址，一摸口袋，只剩一粒带泥的纽扣和一张剧院票根。你觉得该往哪儿去？",
                new StoryPath("去缝衣铺", "缝衣匠一眼认出了纽扣，说那是十年前她给稻草人缝的鼻子。我们把信埋在田边。第二天稻草人的帽檐上钻出一排牵牛花，每朵都朝着小鸟常来的方向。", "田里挂起块新牌子，上面画着一碗谷子。看守和小偷以后一起吃早饭，这事是牵牛花先提议的。"),
                new StoryPath("去旧剧院", "舞台管理员把票根拿到灯下，背面画着最后一排的座位。我们掀起旧椅垫，里面压着演员第一次谢幕时收到的干花。种子在那朵花旁边安了家。", "春天的第一场戏，最晚鼓掌的是最后一排。其实是窗没关好，枝叶轻轻拍了两下椅背。")),
            new FiresideStory("借走倒影的鱼", "water",
                "一条鱼向我借走倒影，说要参加河底的化装舞会。可它回来的时候，我的倒影多了一顶帽子，还坚持要自己选回家的路。我们该相信它，还是先盘问帽子？",
                new StoryPath("跟着倒影", "倒影一路往桥下指。我们找到一只抱着空壳的蜗牛，它刚把房子借给舞会当圆顶。你帮它把壳背好，我把帽子戴到壳尖，它一下成了回家路上最气派的旅客。", "后来河底寄来了合影。我的脸、鱼的尾巴、蜗牛的帽子，全班只有那顶帽子没闭眼。"),
                new StoryPath("问问帽子", "你把帽沿轻轻掀起来。里面竟藏着一张舞会节目单，我被列作「特邀倒影」，还欠一个谢幕。我只好朝河面行礼，鱼和你的倒影一起拍手，溅了我一鼻尖水。", "我把节目单晾干夹进书里。你在最下面添了一行：前排观众，请自备手帕。")),
            new FiresideStory("给明天的慢递", "letter",
                "邮筒上新开了一个很窄的投口，只收寄给明天的东西。我掏了半天口袋，有一颗没说出口的谢谢，还有一枚怎么也拧不准的钟针。你替我选一样？",
                new StoryPath("寄那声谢谢", "我们挤在柜台边，把谢谢仔细折成能穿过投口的样子。次日清晨，你打开信封，里面的字大大方方站在纸中央。我原本只打算悄悄说的，结果你笑得比我还早。", "第二封信寄来一张空纸。你说今天可以当面说。我练习了整整一条街，这次说得刚刚好。"),
                new StoryPath("寄那枚钟针", "明天的钟表匠退回一张收据：慢三分钟，正合用。我们赶去看，他把钟针装在渡船上，专门替追着船跑的人多等一会儿。你和我气喘吁吁抵达时，船刚巧还在。", "后来我们学会提早到码头。空出来的那三分钟，可以用来坐在船头分一个橘子。")),
            new FiresideStory("借来的夜灯", "lantern",
                "渡口有家卖旧灯的小铺。我问最小的灯多少钱，店主摇头，说它只肯被借走。门外有两个人在等天黑，一个提着空竹篮，一个捧着湿乐谱。我们先陪谁走？",
                new StoryPath("提篮的人", "篮子原来是借给迷路小兽搭船的。灯一亮，芦苇边走来三只刺猬。最后那只在篮沿蹭了好久，留下了一枚卷起来的叶子。", "隔天我拆开卷叶，里面是一粒红果。灯铺老板把它埋在门口，说是渡口收到的第一笔船钱。"),
                new StoryPath("捧乐谱的人", "乐谱淋得只剩零星音符。我们把灯举到纸后，水印竟是一条回家的路。乐手一路哼着缺失的段落，唱到最后一个音，正好推开自家门。", "再过那个渡口，我听见一支新曲。空拍处都有船桨划水的声音，熟悉得让我差点跟着唱出来。")),
            new FiresideStory("云台第七张星图", "telescope",
                "观星台墙上挂着六张图，第七个钉子空了很久。守台人把一张白纸递给我，说今晚轮到我们填上它。台阶朝着河，镜筒朝着天，你想先看哪里？",
                new StoryPath("看河面", "河里一颗星忽亮忽暗。我俩追到桥底，才发现那是修船人头顶一盏会晃的灯。我把桥画在纸上，也把那点光留了下来。", "后来船夫把这张图叫作归港图。天阴的时候，星星认不出路，人认得那座桥。"),
                new StoryPath("看天空", "镜筒里两颗星靠得很近，守台人说其中一颗其实离我们远得多。我用两种墨点下它们，旁边添了句，你眼里的邻座，也许隔了很长的路。", "第二年再去云台，钉子下面夹着好多张纸。有小孩把远方的朋友画在旁边，说他们今晚也算挨着看星。")),
            new FiresideStory("雨后的小小花市", "flower",
                "花市打烊时还剩两盆苗，一盆插着「明天才香」的牌子，一盆写着「今天只开一朵」。摊主想请我们替其中一盆找个家。你抱哪盆？",
                new StoryPath("明天才香", "我们把它送给了上夜班的面包师。她每天收工时都闻一闻，直到某个清晨，厨房里忽然多了一股和肉桂完全不同的清香。", "她寄来的食谱末尾添了一句，等面团变软时，去窗边闻闻。整本书我最喜欢这一道工序。"),
                new StoryPath("今天一朵", "等不及走远，我们就把花摆在车站长椅上。每个等车的人能看它几分钟。售票员为它剪了张半票，说这位小乘客今天哪儿都不用去。", "花谢以后，那张旧票被夹进站里的留言簿。有人用铅笔在背面写，那天我误了车，却遇上了一朵花。")),
            new FiresideStory("纸鹤的误投信", "origami",
                "一只纸鹤撞在我的窗框上。它肚子里夹着一张车票，目的地那栏被雨晕成一团。翅膀下有钟楼的素描，票背上沾着面粉。先去哪儿问问？",
                new StoryPath("去钟楼", "守钟人把车票对着灯，露出一行细小的字，邀请下一位听见整点钟声的人去旅行。他听了一辈子的钟，这回终于锁好门，赶上了傍晚的慢车。", "从远方寄来的明信片只写了六个字，火车也会打拍。我们把它贴在钟楼最慢的那根指针下面。"),
                new StoryPath("去面包铺", "面包师认出了车票上的面粉印。她家孩子想给奶奶买张票，却把画出来的车票当真寄了。我用那张纸给奶奶做了邀请函，面包师另外买了张真的。", "奶奶到站时拿着两张票。她说，售票员认那张印刷的，我认我孙女亲手画的。")),
            new FiresideStory("拐角琴房", "violin",
                "我借到一间旧琴房，窗里一架谱台，窗外一棵梧桐。第一弓落下，屋里屋外同时传来和音。一个从隔壁墙后飘来，一个从树叶间落下来。听哪边？",
                new StoryPath("听墙后", "隔壁是个修琴人，他用螺丝刀轻敲木板给我打拍。我们隔着墙合了半首曲子。半首就停，是因为两个人都笑得没法接下一拍。", "现在那面墙上开了个很小的窗。窗沿放两只杯子，一只装螺丝刀，一只装琴弓用的松香。"),
                new StoryPath("听树上", "枝上挂着半片旧风铃，尾端缠住了落叶。我松开叶柄，风铃补上缺了很久的最后一个音。那天我把休止符足足留了两拍给它。", "秋天过后，梧桐落光了叶子。我在乐谱那两个空拍旁画了片小叶子，演奏时仍旧会停下来听一听。")),
            new FiresideStory("少一角的星星饼", "bake",
                "点心铺的最后一盘星饼，每块都缺了一角。师傅说这样就够拼出一份隐藏甜点了。窗台散着碎星尖，手边还有半罐酸梅酱。你想试哪一样？",
                new StoryPath("捡起星尖", "我们把星尖围成一圈，中央留了个小空位。最小的学徒把自己的饼干放进去，忽然认出来，这是他每天上工时经过的小广场，连喷泉都有。", "后来师傅在橱窗里挂了张「今日地图」。想知道今天烤了什么街区，得先从边上咬一口。"),
                new StoryPath("打开梅酱", "我们给每个缺角点上梅酱，再把两块饼干贴成一对小翅膀。第一位客人只买了一对，说要带回家给正在学画鸟的妹妹当模特。", "第二天小姑娘送来一张画。纸上画着两片翅膀和几粒饼屑，小字写，模特有点香，只好凭记忆补完。"))
        };
    }

    internal sealed partial class DragonVoice
    {
        static readonly string[] storyTitles = FiresideStory.Shelf.Select(story => story.Title).ToArray();
        FiresideStory currentStory;
        StoryPath lastPath;

        internal FiresideStory NextStory()
        {
            string title = Vary(storyTitles);
            return FiresideStory.Shelf[Array.IndexOf(storyTitles, title)];
        }

        internal void CloseStory()
        {
            currentStory = null;
            lastPath = null;
        }

        string StoryReply(string plain)
        {
            if (Regex.IsMatch(plain, @"^(给我|请|能不能|可以)?(讲|说|听|来)(一个|个|段)?(小|短|睡前|分支)?故事(给我听|给我|来听听|听听|吧|好吗|吗)?$") ||
                plain == "再讲一个" || plain == "换个故事" || plain == "再讲一个故事")
            {
                currentStory = NextStory();
                lastPath = null;
                return "《" + currentStory.Title + "》\n" + currentStory.Opening + "\n你选「" +
                    currentStory.Paths[0].Label + "」还是「" + currentStory.Paths[1].Label + "」？";
            }
            if (currentStory == null) return null;
            if (plain == "不听了" || plain == "先到这" || plain == "换个话题")
            {
                CloseStory();
                return "好，我把书合上。我们聊点别的。";
            }
            bool more = Regex.IsMatch(plain, @"^(后来|那后来|接着|继续|然后|接下来|再后来|后来怎么样了|后来发生了什么|讲下去|继续讲)$");
            if (lastPath != null && more)
            {
                string ending = lastPath.Postscript;
                CloseStory();
                return ending;
            }
            if (lastPath == null)
            {
                string choice = Regex.Replace(plain, @"^(我想选|我想|我选|我挑|选|选项)", "");
                int index = Array.FindIndex(currentStory.Paths, path => path.Label == choice);
                if (index < 0)
                {
                    if (choice == "一" || choice == "1" || choice == "１" || choice == "第一个") index = 0;
                    else if (choice == "二" || choice == "2" || choice == "２" || choice == "第二个") index = 1;
                    else if (plain == "你选" || plain == "你来选" || plain == "你来决定") index = random.Next(2);
                }
                if (index >= 0)
                {
                    lastPath = currentStory.Paths[index];
                    return lastPath.Ending + "\n要听后记的话，就问我「后来呢」。";
                }
                if (more) return "这条岔路归你。选「" + currentStory.Paths[0].Label + "」或「" + currentStory.Paths[1].Label + "」都可以。";
            }
            CloseStory();
            return null;
        }
    }
}
