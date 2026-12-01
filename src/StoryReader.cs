using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        Window storyReader;
        readonly DragonVoice storyteller = new DragonVoice(new Random());

        internal void OpenStoryReader()
        {
            if (storyReader != null)
            {
                if (storyReader.WindowState == WindowState.Minimized) storyReader.WindowState = WindowState.Normal;
                storyReader.Activate();
                return;
            }
            var reader = CreateStoryReader();
            reader.Owner = this;
            reader.Closed += delegate { storyReader = null; };
            storyReader = reader;
            reader.Show();
        }

        internal Window CreateStoryReader()
        {
            var reader = new Window {
                Title = "GPT龙娘 · 听个故事", ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = Math.Min(630, SystemParameters.WorkArea.Width),
                Height = Math.Min(380, SystemParameters.WorkArea.Height),
                MinWidth = Math.Min(400, SystemParameters.WorkArea.Width),
                MinHeight = Math.Min(300, SystemParameters.WorkArea.Height),
                Background = Brush(Paper), FontFamily = FontUI, UseLayoutRounding = true
            };
            reader.KeyDown += delegate(object sender, KeyEventArgs args) {
                if (args.Key == Key.Escape) { reader.Close(); args.Handled = true; }
            };

            var root = new Grid { Background = Brush(Paper) };
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.32, GridUnitType.Star) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.68, GridUnitType.Star) });
            var cover = new Grid {
                Background = new LinearGradientBrush(Brush("#3C334D").Color, Brush("#725A81").Color, 55)
            };
            var art = new Image { Margin = new Thickness(6, 12, 6, 12), Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
            cover.Children.Add(art);
            root.Children.Add(cover);

            var page = new DockPanel { Margin = new Thickness(22, 20, 20, 16) };
            Grid.SetColumn(page, 1);
            root.Children.Add(page);
            var title = Label("", 24, Ink, true);
            title.TextWrapping = TextWrapping.Wrap;
            title.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(title, Dock.Top);
            page.Children.Add(title);
            var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            DockPanel.SetDock(actions, Dock.Bottom);
            page.Children.Add(actions);
            var text = Label("", 15, Ink);
            text.TextWrapping = TextWrapping.Wrap;
            text.LineHeight = 25;
            text.VerticalAlignment = VerticalAlignment.Top;
            var scroll = new ScrollViewer { Content = text, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            page.Children.Add(scroll);
            reader.Content = root;

            FiresideStory story = storyteller.NextStory();
            StoryPath chosen = null;
            int chapter = 0;
            Action refresh = null;
            Action<string, bool, Action> add = delegate(string label, bool primary, Action act) {
                var b = ButtonShell(label, primary);
                b.Margin = new Thickness(0, 2, 6, 2);
                b.Click += delegate { act(); };
                actions.Children.Add(b);
            };
            refresh = delegate {
                title.Text = story.Title;
                art.Source = app.Art(story.Art);
                AutomationProperties.SetName(art, story.Title + "插画");
                text.Text = chapter == 0 ? story.Opening : chapter == 1 ? chosen.Ending : chosen.Postscript;
                scroll.ScrollToTop();
                actions.Children.Clear();
                if (chapter == 0) {
                    foreach (StoryPath path in story.Paths) {
                        StoryPath branch = path;
                        add(branch.Label, false, delegate { chosen = branch; chapter = 1; refresh(); });
                    }
                } else {
                    if (chapter == 1) add("后来呢？", true, delegate { chapter = 2; refresh(); });
                    else add("听另一条路", false, delegate { chapter = 0; refresh(); });
                    add("换个故事", false, delegate { story = storyteller.NextStory(); chosen = null; chapter = 0; refresh(); });
                }
            };
            refresh();
            HouseTheme.Follow(reader,this,app.State.NightMode);
            reader.Background=HouseTheme.Brush(Paper,false,reader);
            return reader;
        }
    }
}
