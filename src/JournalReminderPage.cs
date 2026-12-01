using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    public partial class StudioWindow
    {
        private Action AddJournalReminders(Panel page)
        {
            var box = new StackPanel();
            var card = Card(box); card.Margin = new Thickness(0, 15, 0, 0); page.Children.Add(card);
            var usage = Label("", 12, Muted);
            box.Children.Add(Section("手帐轻提醒", usage));
            var row = new WrapPanel { Margin = new Thickness(0, 9, 0, 6) };
            var frequency = new ComboBox { MinWidth = 135, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 4, 6, 4) };
            foreach (string mode in new[] { "关闭", "每天最多一次", "每天最多两次" }) frequency.Items.Add(mode);
            AutomationProperties.SetName(frequency, "手帐提醒频率");
            frequency.SelectedIndex = app.State.JournalDailyLimit;
            frequency.SelectionChanged += delegate {
                if (frequency.SelectedIndex >= 0 && app.State.JournalDailyLimit != frequency.SelectedIndex) {
                    app.State.JournalDailyLimit = frequency.SelectedIndex; app.Save(); Refresh();
                }
            };
            var pause = Pill("今天先不提醒", delegate {
                int today = PetState.JournalDay(DateTime.Now);
                app.State.JournalSkipDate = app.State.JournalSkipDate == today ? 0 : today;
                app.Save(); Refresh();
            }, false);
            pause.Margin = new Thickness(9, 0, 0, 0);
            row.Children.Add(frequency); row.Children.Add(pause); box.Children.Add(row);
            var hint = Label("9:00–21:00 之间轻声提醒，两次至少相隔四小时。同一项三天内只提一次。", 12, Muted);
            hint.TextWrapping = TextWrapping.Wrap; box.Children.Add(hint);
            return delegate {
                var state = app.State;
                int today = PetState.JournalDay(DateTime.Now);
                bool paused = state.JournalSkipDate == today;
                int count = state.JournalCountDate == today ? state.JournalCount : 0;
                frequency.SelectedIndex = state.JournalDailyLimit;
                usage.Text = state.JournalDailyLimit == 0 ? "已关闭" : paused ? "今天已暂停" : "今天已提醒 " + count + " 次";
                pause.Content = paused ? "恢复今天的提醒" : "今天先不提醒";
                AutomationProperties.SetName(pause, (string)pause.Content);
                pause.IsEnabled = state.JournalDailyLimit > 0;
            };
        }
    }
}
