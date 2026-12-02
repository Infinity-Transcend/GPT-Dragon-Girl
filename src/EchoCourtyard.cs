using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        private static TextBlock CourtyardText(string value, double size, string color, bool strong = false)
        {
            var text = Label(value, size, color, strong);
            text.TextWrapping = TextWrapping.Wrap;
            return text;
        }

        private StackPanel EchoCourtyard()
        {
            var page = new StackPanel();
            var residents = new StackPanel();
            page.Children.Add(Card(residents));
            var count = Label("", 13, Accent, true);
            AutomationProperties.SetName(count, "桌面分身数量");
            residents.Children.Add(Section("桌上的分身", count));
            var how = CourtyardText("召唤后，可以把她拖到本体或另一只分身身边。自由漫游开启时，她们也会自己相遇。", 13, Muted);
            how.Margin = new Thickness(0, 7, 0, 10);
            residents.Children.Add(how);
            var seats = new UniformGrid { Columns = Companion.MaxEchoes, Margin = new Thickness(-3, 0, -3, 0) };
            residents.Children.Add(seats);
            var controls = new Button[Companion.MaxEchoes];
            var names = new[] { "bell", "origami", "pat-wing" };
            var washes = new[] { "#F8F1E9", "#EDF1F8", "#F2EDF6" };
            for (int i = 0; i < controls.Length; i++)
            {
                int id = i + 1;
                var seat = new StackPanel();
                var frame = Frame(seat, washes[i], null, 11, new Thickness(5, 6, 5, 8));
                frame.Margin = new Thickness(3, 0, 3, 0);
                seats.Children.Add(frame);
                var portrait = new Image { Height = 67, Stretch = Stretch.Uniform };
                app.ShowArt(portrait,names[i]);
                RenderOptions.SetBitmapScalingMode(portrait, BitmapScalingMode.HighQuality);
                seat.Children.Add(portrait);
                var name = Label(Companion.EchoName(id), 15, Ink, true);
                name.HorizontalAlignment = HorizontalAlignment.Center;
                seat.Children.Add(name);
                var manage = Pill("", delegate {
                    if (app.EchoExists(id)) app.RemoveEcho(id);
                    else app.AddEcho(id);
                    Refresh();
                }, false);
                manage.HorizontalAlignment = HorizontalAlignment.Center;
                manage.Margin = new Thickness(0, 5, 0, 0);
                controls[i] = manage;
                seat.Children.Add(manage);
            }
            var manageAll = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var gather = Pill("集合到本体身边", delegate { app.RecallEchoes(); }, false);
            var dismiss = Pill("收回全部分身", delegate { app.RemoveAllEchoes(); Refresh(); }, false);
            manageAll.Children.Add(gather);
            manageAll.Children.Add(dismiss);
            residents.Children.Add(manageAll);

            var encounters = new StackPanel();
            var book = Card(encounters);
            book.Margin = new Thickness(0, 14, 0, 0);
            page.Children.Add(book);
            encounters.Children.Add(Section("相遇图鉴", ""));
            var stage = new Grid();
            stage.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.12, GridUnitType.Star) });
            stage.ColumnDefinitions.Add(new ColumnDefinition());
            var stageFrame = Frame(stage, "#F5F0F6", null, 10, new Thickness(6, 6, 12, 6));
            stageFrame.Margin = new Thickness(0, 9, 0, 8);
            encounters.Children.Add(stageFrame);
            const double figureWidth = 142;
            double figureHeight = figureWidth * 512 / 476;
            var figures = new Canvas { Height = figureHeight };
            stage.Children.Add(new Viewbox { Child = figures, Height = 153, Stretch = Stretch.Uniform });
            var left = new Image { Width = figureWidth, Height = figureHeight, Stretch = Stretch.Uniform };
            var right = new Image { Width = figureWidth, Height = figureHeight, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(left, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(right, BitmapScalingMode.HighQuality);
            figures.Children.Add(left);
            figures.Children.Add(right);
            var exchange = new StackPanel { Margin = new Thickness(12, 5, 0, 5), VerticalAlignment = VerticalAlignment.Center };
            Put(stage, exchange, 0, 1);
            var title = CourtyardText("", 17, Ink, true);
            var first = CourtyardText("", 13, "#5B4B6E");
            var answer = CourtyardText("", 13, "#655A68");
            first.Margin = new Thickness(0, 7, 0, 3);
            exchange.Children.Add(title);
            exchange.Children.Add(first);
            exchange.Children.Add(answer);
            var choices = new WrapPanel();
            encounters.Children.Add(choices);
            var choicesByIndex = new Button[EchoDuet.All.Length];
            int selectedDuet = 0;
            bool maturePreview = app.MatureForm;
            Action<int> select = index => {
                var duet = EchoDuet.All[index];
                selectedDuet=index; maturePreview=app.MatureForm;
                title.Text = duet.Title;
                app.ShowArt(left,duet.LeftPose);
                app.ShowArt(right,duet.RightPose);
                double spacing = figureWidth * duet.ImageCenterSpacing;
                Canvas.SetLeft(right, spacing);
                figures.Width = figureWidth + spacing;
                first.Text = "「" + duet.Greeting(maturePreview) + "」";
                answer.Text = "「" + duet.Reply(maturePreview) + "」";
                for (int j = 0; j < choicesByIndex.Length; j++) {
                    choicesByIndex[j].Background = Brush(j == index ? Accent : Soft);
                    choicesByIndex[j].Foreground = TextBrush(j == index ? "#FFFFFF" : Ink);
                }
            };
            for (int i = 0; i < choicesByIndex.Length; i++) {
                int index = i;
                choicesByIndex[i] = Pill(EchoDuet.All[i].Title, () => select(index), false);
                choices.Children.Add(choicesByIndex[i]);
            }
            select(0);
            updates["echoes"] = delegate {
                if(maturePreview!=app.MatureForm) select(selectedDuet);
                count.Text = app.EchoCount + " / " + Companion.MaxEchoes + " 在场";
                gather.IsEnabled = dismiss.IsEnabled = app.EchoCount > 0;
                manageAll.Opacity = gather.IsEnabled ? 1 : .5;
                for (int i = 0; i < controls.Length; i++) {
                    int id = i + 1;
                    string action = app.EchoExists(id) ? "收回" : "召唤";
                    controls[i].Content = action;
                    AutomationProperties.SetName(controls[i], action + Companion.EchoName(id));
                }
            };
            return page;
        }
    }
}
