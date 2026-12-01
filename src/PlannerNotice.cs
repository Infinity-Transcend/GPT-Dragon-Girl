using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal int PlannerRevision { get; private set; }
        long plannerMinute = -1;
        bool checkedSavedAlarms;
        Window alarmNotice;

        internal void CommitPlanner()
        {
            PlannerRevision++;
            plannerMinute = -1;
            Save();
            SyncAlarmNotice(false);
        }

        internal void TickPlanner()
        {
            var now = DateTime.UtcNow;
            long minute = now.Ticks / TimeSpan.TicksPerMinute;
            if (minute == plannerMinute && !State.CalendarEntries.Any(e => e.SnoozeUtc > 0 && e.SnoozeUtc <= now.Ticks)) return;
            bool firstTick = !checkedSavedAlarms;
            checkedSavedAlarms = true;
            plannerMinute = minute;
            bool changed = false, anyAlert = false;
            foreach (var entry in State.CalendarEntries) {
                bool alert;
                if (Planner.Advance(entry, now, TimeZoneInfo.Local, out alert)) changed = true;
                anyAlert |= alert;
            }
            if (changed) { PlannerRevision++; Save(); }
            if (tray == null) return;
            if (anyAlert && !State.Quiet) {
                System.Media.SystemSounds.Asterisk.Play();
                if (pet != null && !State.Sleeping && FocusStatus == "idle") pet.Say("听，约好的小铃响了。我们去看看吧。", "bell");
            }
            if (anyAlert || firstTick) SyncAlarmNotice(true);
        }

        internal void ResolveAlarm(CalendarEntry entry, bool snooze)
        {
            Planner.Acknowledge(entry, snooze, DateTime.UtcNow);
            CommitPlanner();
            if (studio != null && studio.IsVisible) studio.Refresh();
        }

        void SyncAlarmNotice(bool canOpen)
        {
            if (tray == null || quitting) return;
            var pending = State.CalendarEntries.Where(e => e.PendingUtc > 0).OrderBy(e => e.PendingUtc).ToList();
            if (pending.Count == 0) {
                if (alarmNotice != null) alarmNotice.Close();
                return;
            }
            if (alarmNotice == null) {
                if (!canOpen) return;
                var bounds = SystemParameters.WorkArea;
                var notice = new Window {
                    Title = "GPT龙娘 · 闹钟", Topmost = true, ShowActivated = false, ShowInTaskbar = false,
                    Width = Math.Min(366, bounds.Width), Height = Math.Min(245, bounds.Height),
                    ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.ToolWindow,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI")
                };
                notice.Left = Math.Max(bounds.Left, bounds.Right - notice.Width - 14);
                notice.Top = Math.Max(bounds.Top, bounds.Bottom - notice.Height - 14);
                notice.Closed += delegate { alarmNotice = null; };
                alarmNotice = notice;
            }
            alarmNotice.Content = StudioWindow.AlarmNoticeContent(this, pending[0], pending.Count);
            if (!alarmNotice.IsVisible) alarmNotice.Show();
        }
    }

    public partial class StudioWindow
    {
        internal static UIElement AlarmNoticeContent(Companion app, CalendarEntry entry, int count)
        {
            var panel = new DockPanel { Margin = new Thickness(20, 15, 18, 14), LastChildFill = true };
            var heading = Section("闹钟响了", count > 1 ? "待确认 " + count + " 项" : app.PetName+"的小铃");
            DockPanel.SetDock(heading, Dock.Top); panel.Children.Add(heading);
            var buttons = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            buttons.Children.Add(Pill("稍后 5 分钟", delegate { app.ResolveAlarm(entry, true); }, false));
            buttons.Children.Add(Pill("知道了", delegate { app.ResolveAlarm(entry, false); }, true));
            DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
            var summary = Label(new DateTime(entry.PendingUtc, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm") + "   " + entry.Title, 18, Ink, true);
            summary.TextWrapping = TextWrapping.Wrap;
            panel.Children.Add(new ScrollViewer { Content = summary, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            return Frame(panel, Paper, null, 0, new Thickness(0));
        }
    }
}
