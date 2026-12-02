using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace Lunaria
{
    public sealed class StarGame : Window
    {
        enum Phase
        {
            Ready,
            Playing,
            Paused,
            Finished
        }

        const double Duration = 30;
        static readonly Point[] Places =
        {
            new Point(.115, .44),
            new Point(.275, .22),
            new Point(.42, .64),
            new Point(.57, .41),
            new Point(.735, .69),
            new Point(.88, .32)
        };
        static readonly Brush White = Ink("#FBF6FF"), Muted = Ink("#C1B7D2"), Gold = Ink("#FFDEA1"), Glow = Ink("#FFEED0"), Lilac = Ink("#D7BBF6"), Deep = Ink("#29223C"), Purple = Ink("#806C9C"), Ghost = Ink("#5B4E70");
        readonly Companion app;
        readonly Stopwatch elapsed = new Stopwatch();
        readonly Random random = new Random();
        readonly DispatcherTimer ticker = new DispatcherTimer();
        readonly double[] lights = new double[Places.Length], lives = new double[Places.Length];
        readonly Button[] targets = new Button[Places.Length];
        readonly Border[] medallions = new Border[Places.Length];
        readonly TextBlock[] glyphs = new TextBlock[Places.Length], digits = new TextBlock[Places.Length];
        readonly Canvas sky = new Canvas();
        readonly TextBlock clock = Text("30", 23, White), points = Text("0", 23, White), best = Text("0", 23, Gold);
        readonly TextBlock heading = Text("", 17, White), hint = Text("", 12, Muted);
        readonly Button action = new Button();
        readonly Image portrait = new Image
        {
            Width = 66,
            Height = 72,
            Stretch = Stretch.Uniform
        };
        readonly Rectangle timeBar = new Rectangle
        {
            Fill = Gold,
            RadiusX = 2,
            RadiusY = 2,
            Height = 3,
            RenderTransformOrigin = new Point(0, .5)
        };
        readonly ScaleTransform timeScale = new ScaleTransform();
        Phase stage = Phase.Ready;
        int score, chain, caught, longest, lastSlot = -1;
        double nextStar;
        static readonly string[] praise = { "这颗留给你！我把尾巴卷成个小篮子，接下一颗。", "看，星星在你手心停住了。", "你接得正好，连我的角尖都被照亮了。", "漂亮！我来记这一笔，你继续看星图。" };
        static readonly string[] comfort = { "溜走一颗也没关系，我陪你等下一束金光。", "先挑离手边近的那一颗，我替你看着别处。", "星星跑得快。我把篮口再张大一点，好接。" };
        int misses;
        public StarGame(Companion app)
        {
            this.app = app;
            app.NameOn(this, TitleProperty, "摘星小夜曲 · {0}");
            Width = 714;
            Height = 512;
            MinWidth = 510;
            MinHeight = 428;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            Background = Deep;
            UseLayoutRounding = true;
            var root = new Grid
            {
                Background = Deep
            };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;
            var header = new DockPanel
            {
                Margin = new Thickness(22, 13, 22, 12)
            };
            var stats = new StackPanel
            {
                Orientation = Orientation.Horizontal
            };
            stats.Children.Add(Metric("剩余秒数", clock));
            stats.Children.Add(Metric("本局得分", points));
            stats.Children.Add(Metric("最高纪录", best));
            DockPanel.SetDock(stats, Dock.Right);
            header.Children.Add(stats);
            var title = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            title.Children.Add(Text("摘星小夜曲", 22, White));
            title.Children.Add(Text("S T A R   A T L A S", 9, Lilac));
            header.Children.Add(title);
            root.Children.Add(header);
            var rail = new Grid
            {
                Background = Ghost
            };
            timeBar.RenderTransform = timeScale;
            rail.Children.Add(timeBar);
            Grid.SetRow(rail, 1);
            root.Children.Add(rail);
            var map = new Grid
            {
                ClipToBounds = true
            };
            Grid.SetRow(map, 2);
            root.Children.Add(map);
            map.Children.Add(new Atlas());
            map.Children.Add(sky);
            for (int i = 0; i < Places.Length; i++)
                CreateTarget(i);
            sky.SizeChanged += delegate
            {
                PositionTargets();
            };
            var footer = new Grid
            {
                Margin = new Thickness(14, 5, 20, 8)
            };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition());
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetRow(footer, 3);
            root.Children.Add(footer);
            footer.Children.Add(portrait);
            var copy = new StackPanel
            {
                Margin = new Thickness(9, 5, 10, 5),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(copy, 1);
            footer.Children.Add(copy);
            copy.Children.Add(heading);
            hint.Margin = new Thickness(0, 4, 0, 0);
            hint.TextWrapping = TextWrapping.Wrap;
            copy.Children.Add(hint);
            action.Template = RoundedButtonTemplate();
            action.Background = Lilac;
            action.Foreground = Deep;
            action.FontWeight = FontWeights.SemiBold;
            action.Padding = new Thickness(15, 8, 15, 8);
            action.MinWidth = 82;
            action.Cursor = Cursors.Hand;
            action.VerticalAlignment = VerticalAlignment.Center;
            action.Click += delegate
            {
                Command();
            };
            Grid.SetColumn(action, 2);
            footer.Children.Add(action);
            ticker.Interval = TimeSpan.FromMilliseconds(70);
            ticker.Tick += OnTick;
            PreviewKeyDown += OnKey;
            Deactivated += delegate
            {
                if (stage == Phase.Playing)
                    Pause();
            };
            Closed += delegate
            {
                ticker.Stop();
                ticker.Tick -= OnTick;
                elapsed.Stop();
            };
            best.Text = app.State.HighScore.ToString();
            SetCopy("一起收集星光吧", "点击亮起的金色星位，或按对应的数字键 1–6。连续接住星光可以加分。", "开始摘星", "think");
        }

        static SolidColorBrush Ink(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        static TextBlock Text(string value, double size, Brush color)
        {
            return new TextBlock
            {
                Text = value,
                FontSize = size,
                Foreground = color,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        static StackPanel Metric(string label, TextBlock value)
        {
            var panel = new StackPanel
            {
                MinWidth = 48,
                Margin = new Thickness(11, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            panel.Children.Add(Text(label, 10, Muted));
            value.FontFamily = new FontFamily("Segoe UI");
            value.FontWeight = FontWeights.SemiBold;
            panel.Children.Add(value);
            return panel;
        }

        // Both templates retain the ordinary WPF Button keyboard and automation behavior.
        internal static ControlTemplate RoundedButtonTemplate()
        {
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(content);
            var template = new ControlTemplate(typeof(Button))
            {
                VisualTree = border
            };
            var hover = new Trigger
            {
                Property = UIElement.IsMouseOverProperty,
                Value = true
            };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, .85));
            template.Triggers.Add(hover);
            var focus = new Trigger
            {
                Property = UIElement.IsKeyboardFocusedProperty,
                Value = true
            };
            focus.Setters.Add(new Setter(Control.BackgroundProperty, Ink("#6E5884")));
            template.Triggers.Add(focus);
            return template;
        }

        void CreateTarget(int i)
        {
            var button = new Button
            {
                Width = 58,
                Height = 68,
                Padding = new Thickness(3),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Template = RoundedButtonTemplate(),
                ToolTip = "星位 " + (i + 1)
            };
            var group = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center
            };
            glyphs[i] = Text("✧", 24, Muted);
            glyphs[i].HorizontalAlignment = HorizontalAlignment.Center;
            medallions[i] = new Border
            {
                Width = 40,
                Height = 40,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Background = Deep,
                BorderBrush = Ghost,
                Child = glyphs[i]
            };
            group.Children.Add(medallions[i]);
            digits[i] = Text((i + 1).ToString(), 11, Muted);
            digits[i].HorizontalAlignment = HorizontalAlignment.Center;
            group.Children.Add(digits[i]);
            button.Content = group;
            targets[i] = button;
            AutomationProperties.SetName(button, "星位 " + (i + 1));
            button.Click += delegate
            {
                Collect(i);
            };
            sky.Children.Add(button);
        }

        void PositionTargets()
        {
            for (int i = 0; i < Places.Length; i++)
            {
                Canvas.SetLeft(targets[i], Places[i].X * sky.ActualWidth - 29);
                Canvas.SetTop(targets[i], Places[i].Y * sky.ActualHeight - 23);
            }
        }

        void SetCopy(string top, string sub, string label, string pose)
        {
            heading.Text = top;
            hint.Text = sub;
            action.Content = label;
            app.ShowArt(portrait,pose);
        }

        void Command()
        {
            if (stage == Phase.Playing)
            {
                Pause();
                return;
            }

            if (stage == Phase.Paused)
            {
                Resume();
                return;
            }

            score = 0;
            chain = 0;
            longest = 0;
            caught = 0;
            lastSlot = -1;
            nextStar = 0;
            points.Text = "0";
            clock.Text = "30";
            misses = 0;
            app.Sound(GameCue.Start);
            timeScale.ScaleX = 1;
            Array.Clear(lights, 0, lights.Length);
            elapsed.Reset();
            Resume();
            Step(0);
        }

        void Resume()
        {
            stage = Phase.Playing;
            SetCopy("星光降落了", "点击金色星位或按 1–6。越快收集，得分越高。", "暂停", "focus");
            elapsed.Start();
            ticker.Start();
            DrawLights(elapsed.Elapsed.TotalSeconds);
        }

        void Pause()
        {
            stage = Phase.Paused;
            ticker.Stop();
            elapsed.Stop();
            SetCopy("星图已暂停", "准备好时继续，剩余时间和星光都会保留。", "继续摘星", "sleep");
            DrawLights(elapsed.Elapsed.TotalSeconds);
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && (stage == Phase.Playing || stage == Phase.Paused))
            {
                e.Handled = true;
                if (!e.IsRepeat)
                    Command();
                return;
            }

            int n = (int)e.Key;
            int slot = n - (int)Key.D1;
            if (slot < 0 || slot >= 6)
                slot = n - (int)Key.NumPad1;
            if (slot >= 0 && slot < 6 && stage == Phase.Playing)
            {
                e.Handled = true;
                if (!e.IsRepeat)
                    Collect(slot);
            }
        }

        void OnTick(object sender, EventArgs e)
        {
            Step(elapsed.Elapsed.TotalSeconds);
        }

        void Step(double now)
        {
            if (stage != Phase.Playing)
                return;
            if (now >= Duration)
            {
                Finish();
                return;
            }

            clock.Text = ((int)Math.Ceiling(Duration - now)).ToString();
            timeScale.ScaleX = Math.Max(0, 1 - now / Duration);
            for (int i = 0; i < lights.Length; i++)
                if (lights[i] > 0 && lights[i] <= now)
                {
                    lights[i] = 0;
                    chain = 0;
                    heading.Text = "有一颗星光溜走了";
                    hint.Text = app.GameAside("starMiss",comfort[misses++ % comfort.Length]);
                    app.ShowArt(portrait,"wave");
                    app.Sound(GameCue.Miss);
                    if(misses%3==1)app.CheerAtGame("wave",app.MatureForm?hint.Text:"下一颗会来的，我替你举着篮子。");
                }

            if (now >= nextStar)
            {
                var free = new System.Collections.Generic.List<int>();
                for (int i = 0; i < lights.Length; i++)
                    if (lights[i] == 0 && i != lastSlot)
                        free.Add(i);
                if (free.Count > 0)
                {
                    lastSlot = free[random.Next(free.Count)];
                    lives[lastSlot] = 2.35 - .45 * now / Duration;
                    lights[lastSlot] = now + lives[lastSlot];
                }

                nextStar = now + 1.38 - .36 * now / Duration;
            }

            DrawLights(now);
        }

        void DrawLights(double now)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                bool active = stage == Phase.Playing && lights[i] > now;
                var marker = medallions[i];
                marker.Background = active ? Gold : Deep;
                marker.BorderBrush = active ? Glow : Ghost;
                glyphs[i].Text = active ? "✦" : "✧";
                glyphs[i].Foreground = active ? Deep : Muted;
                digits[i].Foreground = active ? Gold : Muted;
                marker.Opacity = active && !app.State.ReducedMotion ? .91 + .09 * Math.Cos((lights[i] - now) * 7) : 1;
                AutomationProperties.SetName(targets[i], "星位 " + (i + 1) + (active ? "，已点亮" : ""));
            }
        }

        void Collect(int i)
        {
            if (stage != Phase.Playing)
                return;
            double now = elapsed.Elapsed.TotalSeconds;
            if (now >= Duration)
            {
                Finish();
                return;
            }

            // Resolve expired lights even between two UI timer ticks.
            for (int j = 0; j < lights.Length; j++)
                if (lights[j] > 0 && lights[j] <= now)
                {
                    lights[j] = 0;
                    chain = 0;
                }

            if (lights[i] <= now)
            {
                chain = 0;
                heading.Text = "这里还没有星光";
                hint.Text = "我指给你看，选那颗变成金色的。数字键和鼠标都能接。";
                app.ShowArt(portrait,"think");
                app.Sound(GameCue.Miss);
                DrawLights(now);
                return;
            }

            double left = Math.Max(0, Math.Min(1, (lights[i] - now) / lives[i]));
            int gained = 6 + (int)Math.Round(4 * left) + Math.Min(5, chain);
            lights[i] = 0;
            caught++;
            chain++;
            longest = Math.Max(longest, chain);
            score += gained;
            points.Text = score.ToString();
            heading.Text = "接住了！  +" + gained;
            bool accent = chain >= 3 && chain % 3 == 0;
            app.Sound(accent ? GameCue.Combo : GameCue.Catch,(chain-1)%6);
            app.ShowArt(portrait,accent ? "cheer" : chain > 1 ? "happy" : "star");
            string response=app.GameAside(accent?"starChord":"starCatch",accent ? "听到了吗？这一小段和弦是我们一起弹出来的。" : praise[(caught-1)%praise.Length]);
            hint.Text = (chain>1 ? "连中 "+chain+" 颗。 " : "") + response;
            if(caught==1||accent)app.CheerAtGame(accent?"cheer":"star",app.MatureForm?response:accent?"这段和弦是你接出来的！":"看，我们接到第一颗星啦。");
            DrawLights(now);
        }

        void Finish()
        {
            if (stage != Phase.Playing)
                return;
            stage = Phase.Finished;
            ticker.Stop();
            elapsed.Stop();
            clock.Text = "0";
            timeScale.ScaleX = 0;
            DrawLights(Duration);
            int previous = app.State.HighScore;
            app.FinishGame(score);
            app.Sound(GameCue.Finish);
            best.Text = app.State.HighScore.ToString();
            SetCopy(
                score > previous ? "新的摘星纪录！" : "星图收集完成",
                "收集 " + caught + " 颗，最长连击 " + longest + " 次。" + (caught>0 ? "最后这颗夹在你的书签上，归你啦。" : "下一局我陪你先认准一颗。"),
                "再玩一局",
                caught > 0 ? "happy" : "idle");
        }

        sealed class Atlas : FrameworkElement
        {
            readonly Pen thread = new Pen(Ink("#625372"), 1), orbit = new Pen(Ink("#3D354E"), 1), tick = new Pen(Ink("#54465F"), 1);
            readonly Brush[] dust =
            {
                Ink("#736381"),
                Ink("#B79EBC"),
                Ink("#DFCDD6")
            };
            readonly Brush skyBrush = new RadialGradientBrush(Ink("#403650").Color, Ink("#211D2E").Color)
            {
                GradientOrigin = new Point(.5, .55),
                Center = new Point(.5, .55),
                RadiusX = .72,
                RadiusY = .84
            };
            protected override void OnRender(DrawingContext dc)
            {
                double w = ActualWidth, h = ActualHeight;
                if (w < 2 || h < 2)
                    return;
                dc.DrawRectangle(skyBrush, null, new Rect(0, 0, w, h));
                var center = new Point(w * .5, h * .50);
                double unit = Math.Min(w * .37, h * .85);
                for (int ring = 1; ring < 5; ring++)
                    dc.DrawEllipse(null, orbit, center, unit * ring * .34, unit * ring * .34);
                for (int i = 0; i < 48; i++)
                {
                    double a = i * Math.PI / 24, r = unit * 1.02, d = i % 4 == 0 ? 7 : 3;
                    dc.DrawLine(
                        tick,
                        new Point(center.X + r * Math.Cos(a), center.Y + r * Math.Sin(a)),
                        new Point(center.X + (r + d) * Math.Cos(a), center.Y + (r + d) * Math.Sin(a)));
                }

                var stars = new Random(4161);
                for (int i = 0; i < 100; i++)
                {
                    double x = stars.NextDouble() * w, y = stars.NextDouble() * h, r = stars.NextDouble() * 1.05 + .35;
                    dc.DrawEllipse(dust[i % 3], null, new Point(x, y), r, r);
                }

                for (int i = 1; i < Places.Length; i++)
                    dc.DrawLine(
                        thread,
                        new Point(Places[i - 1].X * w, Places[i - 1].Y * h),
                        new Point(Places[i].X * w, Places[i].Y * h));
            }
        }
    }
}
