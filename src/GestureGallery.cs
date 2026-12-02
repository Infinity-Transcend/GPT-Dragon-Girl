using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lunaria
{
    public partial class StudioWindow
    {
        internal void RefreshGalleryForm()
        {
            ScrollViewer old;
            if(!pages.TryGetValue("gallery",out old)) return;
            // Collapsing first detaches the live scene, walking and flight handlers.
            old.Visibility=Visibility.Collapsed;
            body.Children.Remove(old);
            pages.Remove("gallery");
            if(current=="gallery") ShowPage("gallery");
        }

        private StackPanel GalleryPage()
        {
            var page = new StackPanel();
            var hero = Hero("#43384F", "#6D5A7F");
            hero.Height = 187;
            var first = ActionScene.Find("shellphone",app.State.MatureForm);
            var art = HeroArt(hero, first.Art(0), 180);
            AutomationProperties.SetName(art, "图鉴动作预览");
            var before = new Image { Width=art.Width, Height=art.Height, Stretch=art.Stretch,
                HorizontalAlignment=art.HorizontalAlignment, VerticalAlignment=art.VerticalAlignment,
                Margin=art.Margin, Opacity=0, IsHitTestVisible=false };
            hero.Children.Insert(hero.Children.IndexOf(art),before);
            var flying = new FlightSprite(app) {Width=180,Height=171,Margin=art.Margin,
                HorizontalAlignment=art.HorizontalAlignment,VerticalAlignment=art.VerticalAlignment,
                Visibility=Visibility.Collapsed,IsHitTestVisible=false};
            hero.Children.Add(flying);
            var copy = new StackPanel {
                Margin = new Thickness(23, 14, 192, 14), VerticalAlignment = VerticalAlignment.Center
            };
            var title = Label(first.Title, 27, "#FFFAFF", true);
            copy.Children.Add(title);
            var quote = Label(first.Invitation, 14, "#F4EAF9");
            quote.TextWrapping = TextWrapping.Wrap;
            quote.Margin = new Thickness(0, 6, 0, 12);
            copy.Children.Add(quote);
            var replay = ButtonShell("播放三幕", false);
            replay.Background = Brush("#ECE1F3");
            replay.Foreground = TextBrush("#42344D");
            replay.HorizontalAlignment = HorizontalAlignment.Left;
            var controls = new WrapPanel(); controls.Children.Add(replay);
            var stop = Pill("停止演出",app.InterruptScene,false);
            stop.Margin = new Thickness(7,0,0,0); stop.Visibility=Visibility.Collapsed;
            controls.Children.Add(stop); copy.Children.Add(controls);
            hero.Children.Add(copy);
            page.Children.Add(FrameHero(hero));
            var scenesTitle=Label("三幕小剧场",18,Ink,true);
            scenesTitle.Margin=new Thickness(0,15,0,4); page.Children.Add(scenesTitle);
            var shelves = new WrapPanel { Margin=new Thickness(0,0,0,3) };
            page.Children.Add(shelves);
            var stageTiles=new UniformGrid {Columns=4,Margin=new Thickness(-4,0,-4,12)};
            page.Children.Add(stageTiles);
            var weatherShelf=new StackPanel();
            page.Children.Add(weatherShelf);
            page.Children.Add(Label("日常动作",18,Ink,true));

            var atlas = new UniformGrid {
                Columns = 5, Margin = new Thickness(-4, 4, -4, 0)
            };
            page.Children.Add(atlas);
            atlas.SizeChanged += delegate {
                atlas.Columns = Math.Max(3, Math.Min(5, (int)(atlas.ActualWidth / 126)));
            };

            var tiles = new Dictionary<string, Border>();
            string selected = first.Key;
            var orientation = new ScaleTransform();
            var stepOffset = new TranslateTransform();
            var movement = new TransformGroup();
            movement.Children.Add(orientation); movement.Children.Add(stepOffset);
            art.RenderTransformOrigin = new Point(.5, 1);
            art.RenderTransform = movement;
            Action<BitmapSource, double, double, bool> follow = delegate(BitmapSource frame, double phase, double cycles, bool toRight) {
                var style=Stroll.Find(selected);
                if(style==null || app.WalkingStyle!=style) return;
                // Fit the whole short journey beside the text, preserving the same
                // ratio of shoe movement to horizontal travel as on the desktop.
                double stride=app.State.MatureForm ? MatureGait.StrideFor(style)*frame.PixelHeight/512 : style.Stride;
                double scale = Math.Min(171.0/frame.PixelHeight,212.0/(frame.PixelWidth+cycles*stride));
                art.Width = scale * frame.PixelWidth; art.Height = scale * frame.PixelHeight;
                art.Source = frame;
                orientation.ScaleX = toRight ? 1 : -1;
                stepOffset.X = (toRight?phase-cycles:-phase)*stride*scale;
            };
            Action<double,double,bool,FlightStyle> followFlight = delegate(double elapsed,double duration,bool right,FlightStyle pose) {
                if (selected != (pose==FlightStyle.Bank?"fly-bank":"fly")) return;
                bool done=elapsed>=duration;
                flying.Visibility=done ? Visibility.Collapsed : Visibility.Visible;
                art.Visibility=done ? Visibility.Visible : Visibility.Collapsed;
                if (!done) flying.Frame(elapsed,duration,right,pose);
            };
            Action<ActionScene,int> followScene = delegate(ActionScene scene,int stage) {
                if (selected != scene.Key) return;
                stop.Visibility=app.SceneRunning ? Visibility.Visible : Visibility.Collapsed;
                replay.Content="重新播放";
                AutomationProperties.SetName(replay,"重新播放");
                if (stage < 0) return;
                var next=app.Art(scene.Art(stage));
                if (art.Source!=next && !app.State.ReducedMotion && page.IsVisible) {
                    before.Source=art.Source;
                    before.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(200)));
                    art.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(200)));
                }
                art.Source=next;
                quote.Text=(stage+1)+"/"+scene.Beats.Length+" · "+scene.Beats[stage].Name+"　"+scene.Beats[stage].Line;
            };
            var finishPreview=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(1120)};
            finishPreview.Tick+=delegate {
                finishPreview.Stop();
                if(!page.IsVisible || !Pastime.Has(selected))return;
                if(!app.State.ReducedMotion) {
                    before.Source=art.Source;
                    before.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(210)));
                    art.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(210)));
                }
                art.Source=app.Art(selected+"-end");
            };
            page.IsVisibleChanged += delegate {
                if(!page.IsVisible)finishPreview.Stop();
                app.WalkFrameShown -= follow;
                app.SceneChanged -= followScene; app.FlightFrameShown -= followFlight;
                if (page.IsVisible) {
                    app.WalkFrameShown += follow;
                    app.SceneChanged += followScene; app.FlightFrameShown += followFlight;
                    stop.Visibility=app.SceneRunning && app.CurrentScene.Key==selected ? Visibility.Visible : Visibility.Collapsed;
                    if (app.SceneRunning) followScene(app.CurrentScene,app.SceneStage);
                    app.WarmWalk();
                }
            };
            Action<string, string> choose = delegate(string key, string label) {
                finishPreview.Stop();
                app.InterruptScene();
                selected = key;
                var scene=ActionScene.Find(key,app.State.MatureForm);
                var style=Stroll.Find(key);
                stop.Visibility=Visibility.Collapsed; flying.Visibility=Visibility.Collapsed;
                art.Visibility=Visibility.Visible; before.BeginAnimation(OpacityProperty,null);
                art.BeginAnimation(OpacityProperty,null);
                orientation.ScaleX = 1; stepOffset.X = stepOffset.Y = 0;
                art.Width = 180; art.Height = 171;
                copy.Margin = new Thickness(23, 14, style!=null ? 230 : 192, 14);
                art.Source = app.Art(scene==null ? key : scene.Art(0));
                title.Text = label;
                if (scene!=null) {
                    quote.Text=app.PlayScene(scene);
                    if (app.SceneRunning) followScene(scene,app.SceneStage);
                } else if (style!=null || key == "fly" || key=="fly-bank") {
                    app.Act(key);
                    quote.Text = app.State.ReducedMotion ? "已开启减少动态效果。" :
                        app.FocusStatus != "idle" ? "等这一段专注结束，我们再出去走走。" :
                        app.State.Sleeping ? "先叫醒我，再一起出发吧。" : key=="fly" ? "翅膀展开，带你去看看高处的风。" : key=="fly-bank" ? "手给我，我借上升的风绕一道弧，再轻轻落回来。" : style.Line;
                } else {
                    quote.Text = app.PerformGesture(key);
                    if(Pastime.Has(key)) {
                        if(app.State.ReducedMotion)art.Source=app.Art(key+"-end");
                        else if(page.IsVisible)finishPreview.Start();
                    }
                }
                foreach (var tile in tiles) {
                    bool active = tile.Key == selected;
                    tile.Value.Background = Brush(active ? "#F0E9F6" : "#FFFFFF");
                    tile.Value.BorderBrush = HouseTheme.Brush(active ? "#9883AB" : Line,false,tile.Value);
                }
                replay.Content = scene!=null ? "重新播放" : key=="fly" || key=="fly-bank" ? "再次飞行" : style!=null ? "再次散步" : "再做一次";
                AutomationProperties.SetName(replay, replay.Content.ToString());
            };
            replay.Click += delegate { choose(selected, title.Text); };

            var poses = new[,] {
                { "walk-0", "立即散步" }, { "walk-lantern", "提灯夜巡" }, { "walk-posy", "携花缓行" }, { "walk-mail", "踏步送信" }, { "fly", "展翼飞行" }, {"fly-bank","乘风回旋"}, { "map", "展开地图" }, { "sketch", "沿途写生" },
                { "scarf", "递上围巾" }, { "bell", "轻摇铜铃" }, { "water", "给花浇水" }, { "picnic", "草地野餐" },
                { "lantern", "提灯寻路" }, { "telescope", "镜中寻星" },
                { "violin", "拉小提琴" }, { "flower", "低头闻花" }, { "origami", "折一只鹤" },
                { "rain", "撑开雨伞" }, { "bake", "烘星饼干" }, { "letter", "展信细读" },
                { "wave", "招手问好" }, { "stretch", "伸个懒腰" }, { "tea", "品一口茶" },
                { "star", "掌心观星" }, { "curtsy", "提裙行礼" }, { "yawn", "打个哈欠" },
                { "cheer", "雀跃欢呼" }, { "write", "羽笔手记" }, { "peek", "藏袖偷看" }
            };
            Action<Panel,string,string,string> addTile = delegate(Panel target,string key,string label,string illustration) {
                var content = new StackPanel();
                var thumbnail = new Image {
                    Source = app.Art(illustration), Stretch = Stretch.Uniform, Height = target==stageTiles ? 84 : 107,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(thumbnail, BitmapScalingMode.HighQuality);
                content.Children.Add(thumbnail);
                var caption = Label(label, 13, Ink, true);
                caption.Margin = new Thickness(0, 3, 0, 0);
                caption.TextAlignment = TextAlignment.Center;
                content.Children.Add(caption);
                var frame = Frame(content, key == selected ? "#F0E9F6" : "#FFFFFF",
                    key == selected ? "#9883AB" : Line, 12, new Thickness(6, 6, 6, 10));
                tiles.Add(key, frame);
                var button = ButtonShell(label, false);
                var show = ActionScene.Find(key,app.State.MatureForm);
                if (show!=null) {
                    string hint="对她说「"+show.Requests[0]+"」";
                    button.ToolTip=hint;
                    AutomationProperties.SetHelpText(button,hint);
                }
                button.Margin = new Thickness(4);
                button.Padding = new Thickness(0);
                button.Background = Brushes.Transparent;
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                button.VerticalContentAlignment = VerticalAlignment.Stretch;
                button.Content = frame;
                button.Click += delegate { choose(key, label); };
                target.Children.Add(button);
            };
            var shelfButtons=new Dictionary<string,Button>();
            Action<string> showShelf=delegate(string shelf) {
                stageTiles.Children.Clear();
                foreach(var scene in ActionScene.ForForm(app.State.MatureForm)) {
                    tiles.Remove(scene.Key);
                    if(scene.Shelf==shelf) addTile(stageTiles,scene.Key,scene.Title,scene.Art(1));
                }
                foreach(var entry in shelfButtons) {
                    bool active=entry.Key==shelf;
                    entry.Value.Background=Brush(active ? Accent : Soft);
                    entry.Value.Foreground=TextBrush(active ? "#FFFFFF" : Ink);
                }
            };
            foreach(string shelf in ActionScene.Shelves) {
                string name=shelf;
                var tab=Pill(name,delegate {showShelf(name);},false);
                shelfButtons.Add(name,tab);
                shelves.Children.Add(tab);
            }
            showShelf(first.Shelf);
            FillWeatherShelf(weatherShelf, addTile, tiles);
            for (int i=0; i<poses.GetLength(0); i++) addTile(atlas,poses[i,0],poses[i,1],poses[i,0]);
            var pastimesTitle=Label("她的闲趣",18,Ink,true); pastimesTitle.Margin=new Thickness(0,15,0,4);
            page.Children.Add(pastimesTitle);
            var tabs=new WrapPanel(); var cards=new UniformGrid {Columns=3,Margin=new Thickness(-4,3,-4,8)};
            page.Children.Add(tabs); page.Children.Add(cards);
            var choices=new List<Button>();
            Action<int> openShelf=delegate(int index) {
                foreach(var item in Pastime.All)tiles.Remove(item.Key);
                cards.Children.Clear();
                foreach(var item in Pastime.All)if(item.Shelf==index)addTile(cards,item.Key,item.Title,item.Key+"-end");
                for(int i=0;i<choices.Count;i++) {
                    choices[i].Background=Brush(i==index ? Accent : Soft);
                    choices[i].Foreground=TextBrush(i==index ? "#FFFFFF" : Ink);
                }
            };
            for(int i=0;i<Pastime.Shelves.Length;i++) {
                int index=i; var tab=Pill(Pastime.Shelves[i],delegate {openShelf(index);},false);
                choices.Add(tab); tabs.Children.Add(tab);
            }
            openShelf(0);
            return page;
        }
    }
}
