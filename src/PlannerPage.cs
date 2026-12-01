using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Lunaria
{
    public partial class StudioWindow
    {
        static ComboBox PlannerChoice(string name, params string[] options)
        {
            var box = new ComboBox { ItemsSource = options, SelectedIndex = 0, MinHeight = 32,
                Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 3, 7, 3) };
            AutomationProperties.SetName(box, name); return box;
        }

        private StackPanel PlannerPage()
        {
            DateTime selected = DateTime.Today;
            CalendarEntry editing = null;
            bool activateAfterEdit = false;
            var page = new StackPanel();
            var monthCard = new StackPanel();
            page.Children.Add(Card(monthCard));
            var nav = new DockPanel();
            var controls = new WrapPanel();
            DockPanel.SetDock(controls, Dock.Right); nav.Children.Add(controls);
            var currentMonth = Label("", 24, Ink, true);
            nav.Children.Add(currentMonth); monthCard.Children.Add(nav);
            var week = new UniformGrid { Columns = 7, Margin = new Thickness(0, 10, 0, 4) };
            foreach (string w in new[] { "一", "二", "三", "四", "五", "六", "日" }) {
                var l = Label(w, 12, Muted); l.TextAlignment = TextAlignment.Center; week.Children.Add(l);
            }
            monthCard.Children.Add(week);
            var days = new UniformGrid { Columns = 7 }; monthCard.Children.Add(days);
            var selectedCard = new StackPanel();
            var selectedFrame = Card(selectedCard);
            selectedFrame.Margin = new Thickness(0, 10, 0, 0); page.Children.Add(selectedFrame);
            var dateLabel = Label("", 18, Ink, true); selectedCard.Children.Add(dateLabel);
            var dayItems = new StackPanel(); selectedCard.Children.Add(dayItems);
            var title = Entry("日程或闹钟名称", false);
            title.MaxLength = 120; title.Margin = new Thickness(0, 8, 0, 3);
            selectedCard.Children.Add(title);
            var form = new WrapPanel(); selectedCard.Children.Add(form);
            var kind = PlannerChoice("日程类型", "定时提醒", "全天日程");
            var clockBox = Entry("提醒时间 HH:mm", false);
            clockBox.Width = 68; clockBox.Text = DateTime.Now.AddHours(1).ToString("HH:mm");
            clockBox.MaxLength = 5; clockBox.Margin = new Thickness(0, 3, 7, 3);
            var repeat = PlannerChoice("重复方式", Planner.Cadences);
            form.Children.Add(kind); form.Children.Add(clockBox); form.Children.Add(repeat);
            var commit = ButtonShell("添加", true);
            commit.Margin = new Thickness(0, 3, 6, 3); form.Children.Add(commit);
            var cancel = ButtonShell("取消编辑", false);
            cancel.Visibility = Visibility.Collapsed; cancel.Margin = new Thickness(0, 3, 0, 3); form.Children.Add(cancel);
            var message = Label("", 12, Accent); message.TextWrapping = TextWrapping.Wrap;
            message.Visibility = Visibility.Collapsed; selectedCard.Children.Add(message);
            Action<string> feedback = delegate(string note) {
                message.Text = note; message.Visibility = string.IsNullOrEmpty(note) ? Visibility.Collapsed : Visibility.Visible;
            };
            var alarms = new StackPanel();
            var alarmCard = Card(alarms);
            alarmCard.Margin = new Thickness(0, 10, 0, 0); page.Children.Add(alarmCard);
            var count = Label("", 12, Muted);
            alarms.Children.Add(Section("我的闹钟", count));
            var alarmRows = new StackPanel(); alarms.Children.Add(alarmRows);
            int drawnRevision = -1;
            DateTime drawnDay = DateTime.MinValue, drawnToday = DateTime.MinValue;
            Action redraw = null;
            Action<CalendarEntry> beginEdit = delegate(CalendarEntry item) {
                editing = item; activateAfterEdit = false;
                selected = new DateTime(item.StartDay);
                title.Text = item.Title; kind.SelectedIndex = item.Minute < 0 ? 1 : 0;
                if (item.Minute >= 0) clockBox.Text = Planner.Clock(item.Minute);
                repeat.SelectedIndex = item.Repeat;
                commit.Content = "保存修改"; AutomationProperties.SetName(commit, "保存修改");
                cancel.Visibility = Visibility.Visible;
                feedback("可重新选择生效日期和时间。"); redraw();
                title.BringIntoView(); title.Focus(); title.SelectAll();
            };
            Action endEdit = delegate {
                editing = null; title.Text = ""; commit.Content = "添加";
                AutomationProperties.SetName(commit, "添加"); cancel.Visibility = Visibility.Collapsed;
            };
            Action<CalendarEntry> remove = delegate(CalendarEntry item) {
                app.State.CalendarEntries.Remove(item);
                if (item == editing) endEdit();
                app.CommitPlanner(); feedback("已移除「" + item.Title + "」。"); redraw();
            };
            Action<CalendarEntry> toggle = delegate(CalendarEntry item) {
                if (!Planner.Toggle(item, DateTime.UtcNow, TimeZoneInfo.Local)) {
                    beginEdit(item); activateAfterEdit = true;
                    feedback("这次提醒已结束，选一个未来的日期和时间就能再次启用。"); return;
                }
                app.CommitPlanner(); feedback(item.Enabled ? "闹钟已开启。" : "闹钟已关闭。"); redraw();
            };
            redraw = delegate {
                var today = DateTime.Today;
                if (drawnToday != DateTime.MinValue && today != drawnToday && selected == drawnToday && editing == null)
                    selected = today;
                if (drawnRevision == app.PlannerRevision && drawnDay == selected && drawnToday == today) return;
                drawnRevision = app.PlannerRevision; drawnDay = selected; drawnToday = today;
                currentMonth.Text = selected.ToString("yyyy 年 M 月");
                dateLabel.Text = selected.ToString("M 月 d 日  dddd", CultureInfo.GetCultureInfo("zh-CN"));
                var month = new DateTime(selected.Year, selected.Month, 1);
                int offset = ((int)month.DayOfWeek + 6) % 7;
                int cells = ((offset + DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7) * 7;
                days.Children.Clear();
                for (int i = 0; i < cells; i++) {
                    var date = month.AddDays(i - offset);
                    bool marked = app.State.CalendarEntries.Any(e => Planner.OnDay(e, date) && (e.Enabled || e.Repeat == 0));
                    days.Children.Add(MonthDay(date, date.Month == selected.Month, date == selected, date == today,
                        marked, delegate { selected = date; feedback(""); redraw(); }));
                }
                dayItems.Children.Clear();
                var agenda = app.State.CalendarEntries.Where(e => Planner.OnDay(e, selected) && (e.Enabled || e.Repeat == 0))
                    .OrderBy(e => e.Minute).ThenBy(e => e.Title).ToList();
                if (agenda.Count == 0) dayItems.Children.Add(PlannerHint("这一天还空着。"));
                foreach (var entry in agenda) {
                    var e = entry;
                    var line = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                    var actions = Horizontal(); DockPanel.SetDock(actions, Dock.Right); line.Children.Add(actions);
                    actions.Children.Add(PlannerLink("编辑", e.Title, delegate { beginEdit(e); }));
                    if (e.Minute < 0) actions.Children.Add(PlannerLink("删除", e.Title, delegate { remove(e); }));
                    var text = Label((e.Minute < 0 ? "全天" : Planner.Clock(e.Minute)) + "   " + e.Title, 14, Ink);
                    text.TextWrapping = TextWrapping.Wrap; line.Children.Add(text); dayItems.Children.Add(line);
                }
                alarmRows.Children.Clear();
                var now = DateTime.UtcNow;
                var alarmList = app.State.CalendarEntries.Where(e => e.Minute >= 0)
                    .OrderBy(e => e.PendingUtc != 0 ? 0 : e.Enabled ? 1 : 2)
                    .ThenBy(e => Planner.Next(e, now, TimeZoneInfo.Local)).ThenBy(e => e.Minute).ToList();
                count.Text = alarmList.Count(e => e.Enabled) + " 个开启";
                if (alarmList.Count == 0) alarmRows.Children.Add(PlannerHint("在月历中选一天，添加第一个定时提醒。"));
                foreach (var entry in alarmList) {
                    var e = entry;
                    var row = new StackPanel { Margin = new Thickness(0, 8, 0, 2) };
                    var heading = Label(Planner.Clock(e.Minute) + "   " + e.Title, 15, Ink, true);
                    heading.TextWrapping = TextWrapping.Wrap; row.Children.Add(heading);
                    long next = Planner.Next(e, now, TimeZoneInfo.Local);
                    string status = e.PendingUtc > 0 ? "响铃待确认" : e.SnoozeUtc > 0 ? "稍后 " + LocalStamp(e.SnoozeUtc) :
                        !e.Enabled ? (e.Missed ? "已错过" : e.LastDay > 0 && e.Repeat == 0 ? "已结束" : "已关闭") :
                        next > 0 ? "下次 " + LocalStamp(next) : "待提醒";
                    string pattern = e.Repeat == 0 ? new DateTime(e.StartDay).ToString("yyyy/MM/dd") : Planner.Cadences[e.Repeat];
                    row.Children.Add(PlannerHint(pattern + "  ·  " + status));
                    var actions = new WrapPanel(); row.Children.Add(actions);
                    if (e.PendingUtc > 0) {
                        actions.Children.Add(PlannerLink("稍后 5 分钟", e.Title, delegate { app.ResolveAlarm(e, true); redraw(); }));
                        actions.Children.Add(PlannerLink("知道了", e.Title, delegate { app.ResolveAlarm(e, false); redraw(); }));
                    } else {
                        actions.Children.Add(PlannerLink(e.Enabled ? "关闭" : "开启", e.Title, delegate { toggle(e); }));
                    }
                    actions.Children.Add(PlannerLink("编辑", e.Title, delegate { beginEdit(e); }));
                    actions.Children.Add(PlannerLink("删除", e.Title, delegate { remove(e); }));
                    alarmRows.Children.Add(row);
                }
            };
            Action<int> shift = delegate(int delta) {
                var monthIndex = selected.Year * 12 + selected.Month + delta;
                if (monthIndex < 1900 * 12 + 1 || monthIndex > 9998 * 12 + 12) return;
                selected = selected.AddMonths(delta); feedback(""); redraw();
            };
            controls.Children.Add(PlannerNav("‹", "上个月", delegate { shift(-1); }));
            controls.Children.Add(PlannerNav("今天", "回到今天", delegate { selected = DateTime.Today; feedback(""); redraw(); }));
            controls.Children.Add(PlannerNav("›", "下个月", delegate { shift(1); }));
            kind.SelectionChanged += delegate {
                var visible = kind.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
                clockBox.Visibility = repeat.Visibility = visible;
            };
            cancel.Click += delegate { endEdit(); feedback(""); };
            commit.Click += delegate {
                int minute = -1;
                if (kind.SelectedIndex == 0) {
                    DateTime time;
                    if (!DateTime.TryParseExact(clockBox.Text.Trim().Replace('：', ':'), new[] {"H:mm", "HH:mm"}, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out time)) { feedback("时间请写成 09:30 这样的格式。"); return; }
                    minute = time.Hour * 60 + time.Minute;
                }
                try {
                    CalendarEntry item;
                    if (editing == null) {
                        item = Planner.New(title.Text, selected, minute, repeat.SelectedIndex, DateTime.UtcNow, TimeZoneInfo.Local);
                        app.State.CalendarEntries.Add(item);
                    }
                    else {
                        int index = app.State.CalendarEntries.IndexOf(editing);
                        if (index < 0) { endEdit(); feedback("这条记录已被移除。"); return; }
                        item = Planner.Edit(editing, title.Text, selected, minute, repeat.SelectedIndex, activateAfterEdit,
                            DateTime.UtcNow, TimeZoneInfo.Local);
                        app.State.CalendarEntries[index] = item;
                    }
                    app.CommitPlanner(); endEdit(); feedback("已记好「" + item.Title + "」。"); redraw();
                }
                catch (ArgumentException ex) { feedback(ex.Message); }
            };
            updates["planner"] = redraw; redraw(); return page;
        }

        private static string LocalStamp(long utc) {
            return new DateTime(utc, DateTimeKind.Utc).ToLocalTime().ToString("M/d HH:mm");
        }

        private static TextBlock PlannerHint(string message) {
            var label = Label(message, 12, Muted);
            label.TextWrapping = TextWrapping.Wrap; label.Margin = new Thickness(0, 3, 0, 2);
            return label;
        }

        private static Button PlannerNav(string label, string accessible, Action action) {
            var b = ButtonShell(label, false);
            b.Padding = new Thickness(9, 4, 9, 4); b.Margin = new Thickness(3, 0, 0, 0);
            AutomationProperties.SetName(b, accessible); b.Click += delegate { action(); }; return b;
        }

        private static Button PlannerLink(string label, string item, Action action) {
            var b = PlannerNav(label, label + " " + item, action); b.FontSize = 12;
            b.Padding = new Thickness(8, 3, 8, 3); b.Margin = new Thickness(0, 3, 4, 0); return b;
        }

        private static Button MonthDay(DateTime date, bool month, bool selected, bool today, bool marked, Action action) {
            var b = ButtonShell(date.Day.ToString(), false);
            b.Background = selected ? Brush(Accent) : today ? Brush(Soft) : Brushes.Transparent;
            b.Height = 32; b.Margin = new Thickness(1); b.Padding = new Thickness(0);
            var item = new Grid { MinWidth = 22 };
            var number = Label(date.Day.ToString(), 14,
                selected ? "#FFFFFF" : !month ? "#A499AD" : today ? Accent : Ink, selected || today);
            number.HorizontalAlignment = HorizontalAlignment.Center; item.Children.Add(number);
            if (marked) item.Children.Add(new Ellipse { Width = 4, Height = 4,
                Margin = new Thickness(0, 0, 0, 1), HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom, Fill = TextBrush(selected ? "#FFFFFF" : Accent) });
            b.VerticalContentAlignment = VerticalAlignment.Stretch;
            b.Content = item;
            string name = date.ToString("yyyy-MM-dd") + (today ? " 今天" : "") + (marked ? " 有安排" : "");
            AutomationProperties.SetName(b, name); b.ToolTip = name; b.Click += delegate { action(); };
            return b;
        }
    }
}
