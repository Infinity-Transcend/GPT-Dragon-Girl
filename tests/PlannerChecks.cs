using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lunaria
{
    internal static class PlannerChecks
    {
        static DateTime Utc(int day, int h, int m) { return new DateTime(2026,12,day,h,m,0,DateTimeKind.Utc); }

        internal static void Run(string parent, Action<bool,string> expect)
        {
            var zone = TimeZoneInfo.Utc;
            var fri = Utc(4,8,0);
            var weekday = Planner.New("出门", fri, 9*60, 2, fri, zone);
            bool alert;
            expect(Planner.Next(weekday, fri, zone) == Utc(4,9,0).Ticks &&
                !Planner.Advance(weekday, Utc(4,8,59), zone, out alert), "Weekday alarm waits for local clock time");
            expect(Planner.Advance(weekday, Utc(4,9,0), zone, out alert) && alert &&
                !Planner.Advance(weekday, Utc(4,9,1), zone, out alert), "An occurrence rings exactly once");
            Planner.Acknowledge(weekday, false, Utc(4,9,1));
            expect(!Planner.Advance(weekday, Utc(6,12,0), zone, out alert) &&
                Planner.Next(weekday, Utc(6,12,0), zone) == Utc(7,9,0).Ticks,
                "Monday-to-Friday alarm skips the weekend");
            var weekend = Planner.New("烤饼干", fri, 10*60, 3, fri, zone);
            expect(Planner.Next(weekend, fri, zone) == Utc(5,10,0).Ticks &&
                Planner.OnDay(weekend,Utc(6,0,0)) && !Planner.OnDay(weekend,Utc(7,0,0)), "Weekend alarm and calendar agree");
            var past = Planner.New("早茶", fri, 9*60, 0, fri, zone);
            expect(Planner.Advance(past, Utc(5,10,0), zone, out alert) && !alert && past.Missed && !past.Enabled,
                "Stale one-shot alarm is recorded without a late ring");
            var diary = Planner.New("花开了", fri, -1, 0, fri, zone);
            expect(Planner.OnDay(diary, fri) && !Planner.Advance(diary, Utc(4,12,0), zone, out alert),
                "All-day calendar entries remain silent");
            bool refusedPast = false;
            try { Planner.New("过期", fri, 420, 0, fri, zone); } catch (ArgumentException) { refusedPast = true; }
            expect(refusedPast, "Past one-shot reminders are rejected before saving");
            var recurring = Planner.New("读书", fri, 7*60, 1, fri, zone);
            Planner.Advance(recurring, fri, zone, out alert);
            expect(!alert && Planner.Next(recurring,fri,zone) == Utc(5,7,0).Ticks, "Creating a repeating alarm after today's time starts with the next day");
            Planner.Toggle(recurring, fri, zone);
            expect(!Planner.Advance(recurring, Utc(5,7,0), zone, out alert) &&
                Planner.Toggle(recurring, Utc(5,12,0), zone) &&
                Planner.Next(recurring,Utc(5,12,0),zone) == Utc(6,7,0).Ticks, "Disabling then re-enabling a repeating alarm skips disabled occurrences");
            var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
            expect(Planner.UtcDue(new DateTime(2026,3,8),150,eastern) == new DateTime(2026,3,8,7,0,0,DateTimeKind.Utc).Ticks,
                "Nonexistent spring-forward alarm time advances to the first valid minute");
            var fall = new DateTime(2026,11,1,5,30,0,DateTimeKind.Utc);
            var ambiguous = Planner.New("起床", new DateTime(2026,11,1),90,1,fall.AddHours(-2),eastern);
            expect(Planner.Advance(ambiguous,fall,eastern,out alert) && alert &&
                !Planner.Advance(ambiguous,fall.AddHours(1),eastern,out alert), "Repeated fall-back wall time rings once");
            var dir = Path.Combine(parent, "planner-" + Guid.NewGuid().ToString("N"));
            try {
                var store = new StateStore(dir);
                var s = new PetState();
                var single = Planner.New("出门", fri, 9*60, 0, fri, zone);
                s.CalendarEntries.Add(single); s.CalendarEntries.Add(diary);
                expect(Planner.Advance(single, Utc(4,10,15), zone, out alert) && alert, "An alarm missed during sleep rings on wake within twelve hours");
                store.Save(s); s = store.Load(); single = s.CalendarEntries[0];
                expect(single.PendingUtc == Utc(4,9,0).Ticks && !Planner.Advance(single,Utc(4,10,15),zone,out alert),
                    "Restart restores a pending alert without duplicating its occurrence");
                Planner.Acknowledge(single, true, Utc(4,10,15)); store.Save(s);
                single = store.Load().CalendarEntries[0];
                expect(!Planner.Advance(single,Utc(4,10,19),zone,out alert) &&
                    Planner.Advance(single,Utc(4,10,20),zone,out alert) && alert, "A snoozed one-shot rings five minutes later after restart");
                Planner.Acknowledge(single, false, Utc(4,10,20));
                expect(!single.Enabled && single.PendingUtc == 0 && !Planner.Toggle(single,Utc(5,8,0),zone),
                    "Acknowledged one-shot can be rescheduled but cannot reactivate in the past");
                var daily = Planner.New("跨日小铃", fri, 9*60, 1, fri, zone);
                Planner.Advance(daily,Utc(4,9,0),zone,out alert);
                Planner.Acknowledge(daily,true,Utc(5,8,59));
                s.CalendarEntries.Add(daily); store.Save(s);
                string dailyId = daily.Id;
                daily = store.Load().CalendarEntries.Single(e => e.Id == dailyId);
                expect(!Planner.Advance(daily,Utc(5,9,0),zone,out alert) && !alert &&
                    Planner.Advance(daily,Utc(5,9,4),zone,out alert) && alert &&
                    daily.PendingUtc == Utc(5,9,4).Ticks && daily.LastDay == Utc(5,0,0).Ticks &&
                    !Planner.Advance(daily,Utc(5,9,5),zone,out alert) && !alert,
                    "Snoozing across the next day's regular alarm rings once after restart");
                Planner.Acknowledge(daily,false,Utc(5,9,6));
                expect(Planner.Next(daily,Utc(5,9,6),zone) == Utc(6,9,0).Ticks,
                    "Daily alarm resumes its normal schedule after a merged snooze");
                var live = new Companion(dir);
                var local = DateTime.Now.AddMinutes(-2);
                var testAlert = Planner.New("时钟联动",local.Date,local.Hour*60+local.Minute,0,DateTime.UtcNow.AddDays(-2),TimeZoneInfo.Local);
                live.State.CalendarEntries.Clear(); live.State.CalendarEntries.Add(testAlert);
                live.TickPlanner();
                var reopened = new Companion(dir);
                reopened.TickPlanner();
                var restored = reopened.State.CalendarEntries.Single();
                expect(restored.PendingUtc > 0 && restored.PendingUtc == testAlert.PendingUtc &&
                    reopened.PlannerRevision == 0, "Companion tick persists delivery and an immediate restart never rings twice");
                reopened.ResolveAlarm(restored,true);
                expect(new Companion(dir).State.CalendarEntries.Single().SnoozeUtc > DateTime.UtcNow.Ticks,
                    "Companion snooze action reaches persistent storage");
            } finally {
                foreach (string file in new[] {"companion.xml","companion.xml.bak","companion.xml.tmp"}) File.Delete(Path.Combine(dir,file));
                if (Directory.Exists(dir)) Directory.Delete(dir);
            }
        }

        static T Find<T>(DependencyObject root, string name) where T: DependencyObject
        {
            var value = root as T;
            if (value != null && AutomationProperties.GetName(value) == name) return value;
            for (int i=0; i<VisualTreeHelper.GetChildrenCount(root); i++) {
                var found = Find<T>(VisualTreeHelper.GetChild(root,i), name);
                if (found != null) return found;
            }
            return null;
        }

        internal static void Window(StudioWindow window, Companion app, Action<bool,string> expect)
        {
            window.ShowPage("planner");
            var page = (FrameworkElement)window.Content;
            page.Measure(new Size(window.Width,window.Height)); page.Arrange(new Rect(0,0,window.Width,window.Height)); page.UpdateLayout();
            Action<string> click = delegate(string name) {
                var button = Find<Button>(page,name);
                if (button == null) throw new InvalidOperationException("Missing planner button " + name);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); page.UpdateLayout();
            };
            click("下个月");
            var day = DateTime.Today.AddMonths(1);
            var title = Find<TextBox>(page, "日程或闹钟名称");
            title.Text = "测试晨钟";
            Find<TextBox>(page,"提醒时间 HH:mm").Text = "08:05";
            click("添加");
            var alarm = app.State.CalendarEntries.Single(e => e.Title == "测试晨钟");
            expect(alarm.Minute == 485 && alarm.StartDay == day.Ticks, "Selected calendar date and time create the intended alarm");
            click("关闭 测试晨钟"); expect(!alarm.Enabled,"Calendar alarm list disables an alarm");
            click("编辑 测试晨钟"); title.Text = "改名晨钟"; click("保存修改");
            expect(!app.State.CalendarEntries.Single(e => e.Id == alarm.Id).Enabled &&
                Find<Button>(page,"开启 改名晨钟") != null, "Renaming a disabled alarm keeps it disabled in the calendar");
            click("编辑 改名晨钟"); Find<TextBox>(page,"提醒时间 HH:mm").Text = "08:06"; click("保存修改");
            alarm = app.State.CalendarEntries.Single(e => e.Id == alarm.Id);
            bool alert;
            DateTime newDue = new DateTime(Planner.UtcDue(day,486,TimeZoneInfo.Local),DateTimeKind.Utc);
            expect(alarm.Minute == 486 && !alarm.Enabled && !Planner.Advance(alarm,newDue,TimeZoneInfo.Local,out alert) && !alert,
                "Changing the time of a disabled alarm does not ring or re-arm it");
            click("开启 改名晨钟"); click("编辑 改名晨钟");
            title.Text = "测试手记"; Find<ComboBox>(page,"日程类型").SelectedIndex = 1; click("保存修改");
            expect(app.State.CalendarEntries.Any(e => e.Id == alarm.Id && e.Minute == -1 && e.Title == "测试手记"),
                "Editing converts an alarm into an all-day entry without duplicating it");
            click("删除 测试手记");
            expect(!app.State.CalendarEntries.Any(e => e.Id == alarm.Id),"Calendar removes the selected entry");
            var expired = new CalendarEntry { Id = Guid.NewGuid().ToString("N"), Title = "昨日提醒",
                StartDay = DateTime.Today.AddDays(-1).Ticks, Minute = 480, LastDay = DateTime.Today.AddDays(-1).Ticks, Enabled = false };
            app.State.CalendarEntries.Add(expired); app.CommitPlanner(); window.Refresh(); page.UpdateLayout();
            click("开启 昨日提醒"); click("下个月"); click("保存修改");
            var rearmed = app.State.CalendarEntries.Single(e => e.Id == expired.Id);
            expect(rearmed.Enabled && rearmed.StartDay > DateTime.Today.Ticks,
                "Explicit enable-and-reschedule reactivates an expired one-shot");
            click("删除 昨日提醒");
            var notice = new CalendarEntry { Id = Guid.NewGuid().ToString("N"), Title = "小铃测试",
                StartDay = day.Ticks, Minute = 480, PendingUtc = DateTime.UtcNow.Ticks };
            app.State.CalendarEntries.Add(notice);
            var noticeUi = (FrameworkElement)StudioWindow.AlarmNoticeContent(app,notice,1);
            noticeUi.Measure(new Size(355,200)); noticeUi.Arrange(new Rect(0,0,355,200)); noticeUi.UpdateLayout();
            Find<Button>(noticeUi,"稍后 5 分钟").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            expect(notice.SnoozeUtc > DateTime.UtcNow.Ticks && notice.PendingUtc == 0,
                "Floating alarm's five-minute button snoozes without opening the panel");
            app.State.CalendarEntries.Remove(notice); app.CommitPlanner();
            Find<ComboBox>(page,"日程类型").SelectedIndex = 0;
            click("回到今天");
        }
    }
}
