using System;
using System.Collections.Generic;

namespace Lunaria
{
    internal sealed class DeskReaction
    {
        internal readonly string Pose, Words;
        internal DeskReaction(string pose, string words) { Pose = pose; Words = words; }
    }

    internal sealed class DeskReactionDeck
    {
        sealed class Gesture
        {
            internal readonly string Pose;
            internal readonly string[] Lines;
            internal Gesture(string pose, string words) { Pose = pose; Lines = words.Split('|'); }
        }

        static readonly Gesture[][] moods = {
            new Gesture[0],
            // Repeated input with a nearly still pointer may also be scrolling. Speak
            // about what the pet is doing, without guessing what is on the screen.
            new[] {
                new Gesture("write", "沙沙。我也写一行，写完就把笔尖抬起来等你。|你忙你的。我把自己的小点子记在页边。|我的墨水够写一下午，桌角借我放个笔帽就好。"),
                new Gesture("origami", "我把纸沿压平些，折起来就轻一点。|这只小纸鸟先站我指头上，等你有空再飞。|这一折有点歪，我偷偷把它折成翅膀。"),
                new Gesture("knitmitts", "你按自己的节奏来，我织我的。刚好凑一桌。|我数针脚的时候也会停一停，你看，这行就匀了。|毛线团滚到裙摆下面了，尾巴正好替我拦住它。"),
                new Gesture("sketch", "我画到这条线的时候，故意给它留了一个小弯。|桌边空了一小块，刚好够我画只打瞌睡的龙。|铅笔转半圈又尖了。你忙，我再添两笔。"),
                new Gesture("pressmaple", "我把叶柄露在书外面，你抬眼就能找到我这页。|今天挑了片小枫叶，轻轻夹进去，连书都没响。|这张叶子书签我替你压一压边。")
            },
            new[] {
                new Gesture("windfish", "小鱼的尾巴转了个弯，我的也差点跟过去。|你看这条鱼，稍微换个方向，身上的银线就亮了。|我给风向鱼让点地方游，咱们各忙各的。"),
                new Gesture("map", "要是桌边有小路，我想在转角画个甜饼铺。|我把地图摊平了。今天用指尖走一趟就够。|这条小路兜半圈又回来了，真像尾巴画的。"),
                new Gesture("leaflens", "叶脉也会拐弯，我正沿着最细的那条走。|镜片往旁边挪一点，瞧，发现一条小岔路。|我本想数叶脉，数着数着就跟它去散步了。"),
                new Gesture("peek", "我从这边探一下头。好啦，你接着来。|看见我翘起来的角尖了吗？它比我先露面。|我藏得挺好的，尾巴尖却总比我热情。"),
                new Gesture("willowring", "我把小枝的两头引到一块儿，总算接上啦。|柳枝绕过去，再穿回来，一会儿就有个小圆圈。|我慢慢转这一圈，好让嫩芽都朝外面。")
            },
            new[] {
                new Gesture("tea", "我的杯口冒了一个小小的热气圈。|把杯子捧一会儿也很好。我就在这儿。|茶叶慢慢沉下去了，我想再坐一会儿。"),
                new Gesture("telescope", "我来给桌角望风，望远镜往这边转一点。|镜筒里正好盛得下一小块天。我要把它看仔细。|这会儿安安静静的，很适合找一颗不显眼的小星星。"),
                new Gesture("seedpot", "土面鼓了一小点。我再陪它等一会儿。|我想看着这颗种子慢慢长，今天只看也挺好。|刚浇过的土颜色深一点。我的小花盆就放这儿。"),
                new Gesture("star", "我捧着这一点星光陪你坐一会儿。|今天这颗小星星特别乖，安安静静躺在我手上。|看，它的一个角刚好贴着我的指尖。"),
                new Gesture("foldfan", "我轻轻摇两下，风到你那边应该只剩一点点。|扇面上的山很小。今天我们就在山脚歇一会儿。|你不用招呼我，我在桌角摇会儿小扇。")
            },
            new[] {
                new Gesture("wave", "我在这儿。尾巴刚才已经替我招过一回手了。|桌边又有伴啦。来，跟我的翅尖碰个面。|嗨，我正好抬头。见到你真好。"),
                new Gesture("letter", "我折了个小信封。你有空再拆，我先替你拿着。|这封信只有一行字，就是我刚刚想跟你说的你好。|信封角上有颗歪星星。认出来啦？是我的落款。"),
                new Gesture("flower", "刚好挑了一朵花，最精神的那一面留给你。|给你看看我手里的花。花没说话，我替它打个招呼。|这朵花往你那边偏了偏。眼光跟我一样好。"),
                new Gesture("citrusice", "橘子片还浮在杯沿。把有阳光颜色的那杯留给你。|我把冰块放轻些。你回来得巧，杯子刚好。|这一杯我转了半圈，最好看的橘子在你这边。"),
                new Gesture("curtsy", "裙边提好，向你行个很小很小的见面礼。|让我郑重一下，见到你这件事值得我提一提裙角。|今天这个屈膝礼刚练顺，正好给你看。")
            }
        };

        readonly Random random;
        readonly Queue<int>[] poses = new Queue<int>[moods.Length];
        readonly int[] lastPose = new int[moods.Length];
        readonly Dictionary<Gesture, int> lastWords = new Dictionary<Gesture, int>();
        internal DeskReactionDeck(Random random)
        {
            this.random = random;
            for (int i = 0; i < moods.Length; i++) { poses[i] = new Queue<int>(); lastPose[i] = -1; }
        }
        internal DeskReaction Draw(DeskActivity activity)
        {
            int group = (int)activity;
            var options = moods[group];
            var queue = poses[group];
            if (queue.Count == 0) {
                int[] order = new int[options.Length];
                for (int i = 0; i < order.Length; i++) order[i] = i;
                for (int i = order.Length - 1; i > 0; i--) {
                    int j = random.Next(i + 1), old = order[i]; order[i] = order[j]; order[j] = old;
                }
                if (order[0] == lastPose[group]) { int old = order[0]; order[0] = order[1]; order[1] = old; }
                foreach (int index in order) queue.Enqueue(index);
            }
            lastPose[group] = queue.Dequeue();
            var gesture = options[lastPose[group]];
            int chance = activity == DeskActivity.Returned ? 48 : activity == DeskActivity.Still ? 16 : 26;
            if (random.Next(100) >= chance) return new DeskReaction(gesture.Pose, null);
            int previous;
            bool hasPrevious = lastWords.TryGetValue(gesture, out previous);
            int choice = random.Next(gesture.Lines.Length - (hasPrevious ? 1 : 0));
            if (hasPrevious && choice >= previous) choice++;
            lastWords[gesture] = choice;
            return new DeskReaction(gesture.Pose, gesture.Lines[choice]);
        }
    }
}
