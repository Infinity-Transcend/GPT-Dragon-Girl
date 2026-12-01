using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        private static void CheckJournalRules(string profile)
        {
            DateTime utc = DateTime.UtcNow.Date.AddDays(-6).AddHours(2);
            DateTime local = utc.AddHours(8);
            var state = new PetState();
            var done = new PetTask { Id = 1, Text = "已完成", Done = true };
            var muted = new PetTask { Id = 2, Text = "略过", SkipReminders = true };
            var first = new PetTask { Id = 3, Text = "还书" };
            var second = new PetTask { Id = 4, Text = "寄明信片" };
            state.Tasks.AddRange(new[]{done,muted,first,second});
            PetTask choice;
            Expect(!state.TakeJournalReminder(utc,local.Date.AddHours(8),out choice) &&
                !state.TakeJournalReminder(utc,local.Date.AddHours(21),out choice), "Journal reminders respect 09:00–21:00 local time");
            Expect(state.TakeJournalReminder(utc,local,out choice) && choice==first && state.JournalCount==1,
                "Gentle reminders default to once daily, choose an old unfinished task and skip muted and completed entries");
            Expect(!state.TakeJournalReminder(utc.AddHours(8),local.AddHours(8),out choice), "Daily cap holds even after a long idle period");
            state.JournalDailyLimit=2;
            Expect(!state.TakeJournalReminder(utc.AddHours(3.95),local.AddHours(3.95),out choice) &&
                state.TakeJournalReminder(utc.AddHours(4),local.AddHours(4),out choice) && choice==second,
                "Raising the daily cap keeps at least four hours between nudges and rotates tasks");
            var store = new StateStore(Path.Combine(profile,"journal-reminder"));
            try {
                store.Save(state);
                var restored=store.Load();
                Expect(restored.JournalCount==2 && restored.JournalDailyLimit==2 && !restored.TakeJournalReminder(utc.AddHours(8),local.AddHours(8),out choice),
                    "Restart restores the daily budget, per-item timestamps and preferences");
                restored.JournalSkipDate=PetState.JournalDay(local.AddDays(3));
                Expect(!restored.TakeJournalReminder(utc.AddDays(1),local.AddDays(1),out choice) &&
                    !restored.TakeJournalReminder(utc.AddDays(3),local.AddDays(3),out choice) &&
                    restored.TakeJournalReminder(utc.AddDays(4),local.AddDays(4),out choice) && choice.Id==3,
                    "Three-day per-item cooldown and pause-for-today expire independently");
            } finally {
                string dir=Path.Combine(profile,"journal-reminder");
                if(Directory.Exists(dir)){foreach(string name in Directory.GetFiles(dir)) File.Delete(name);Directory.Delete(dir);}
            }
            state=new PetState();
            state.EditJournalNote("一段只写给自己的话",utc);
            Expect(!state.TakeJournalReminder(utc.AddMinutes(44),local.AddMinutes(44),out choice) &&
                state.TakeJournalReminder(utc.AddMinutes(45),local.AddMinutes(45),out choice) && choice==null,
                "Notes settle for 45 minutes before a gentle check-in");
            var voice=new DragonVoice(new Random(7));
            Expect(!voice.JournalLine(choice).Contains(state.Note) && !state.TakeJournalReminder(utc.AddDays(4),local.AddDays(4),out choice),
                "A memo reminder does not quote private text and a completed reminder is not repeated for the same revision");
            state.EditJournalNote("改过的一页",utc.AddDays(4));
            state.RemindAboutNote=false;
            Expect(!state.TakeJournalReminder(utc.AddDays(5),local.AddDays(5),out choice),"Memo can be excluded");
            state.RemindAboutNote=true;
            Expect(state.TakeJournalReminder(utc.AddDays(5),local.AddDays(5),out choice) && choice==null,"Changed memo can be reminded later");
            var unicode=new PetTask{Text="✨"+String.Concat(Enumerable.Repeat("🌷",30))+"\n文学社"};
            string shortened=voice.JournalLine(unicode);
            Expect(shortened.Contains("…") && !shortened.Contains("\n") && shortened.Length<85 &&
                !System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(shortened)).Contains("�"),"Long task excerpts remain short without splitting surrogate pairs");
            state=new PetState();
            state.Tasks.Add(new PetTask{Id=1,Text="刚刚写下",AddedUtc=utc.Ticks});
            Expect(!state.TakeJournalReminder(utc.AddMinutes(40),local.AddMinutes(40),out choice) &&
                state.TakeJournalReminder(utc.AddHours(1),local.AddHours(1),out choice),"New tasks are not echoed straight back to their author");
        }

        private static void CheckJournalDelivery(string profile,string previews)
        {
            string dir=Path.Combine(profile,"reminder-delivery");
            var app=new Companion(dir);
            var pet=new PetWindow(app);
            app.AttachSceneTestPet(pet);
            DateTime utc=DateTime.UtcNow.Date.AddDays(-3).AddHours(2),local=utc.AddHours(8);
            try {
                app.State.Tasks.Add(new PetTask {Id=1,Text="去图书馆还花草图鉴"});
                app.State.Quiet=true;
                bool quiet=app.OfferJournalReminder(utc,local);
                app.State.Quiet=false;app.State.Sleeping=true;
                bool asleep=app.OfferJournalReminder(utc,local);
                app.State.Sleeping=false;app.State.PausedSeconds=20;
                bool focus=app.OfferJournalReminder(utc,local);
                Expect(!quiet && !asleep && !focus && app.State.JournalCount==0,"Quiet, sleep and paused focus postpone the journal without spending its daily budget");
                app.State.PausedSeconds=0;
                Expect(app.OfferJournalReminder(utc,local),"Scheduled journal delivery reaches the desktop speech bubble");
                var caption=FindChild<TextBlock>((FrameworkElement)pet.Content,t=>t.Text.Contains("去图书馆还花草图鉴"));
                var restored=new Companion(dir);
                Expect(caption!=null && ((Border)caption.Parent).IsHitTestVisible && restored.State.JournalCount==1 &&
                    restored.State.Tasks[0].MentionedUtc==utc.Ticks,"Displayed notebook prompt contains the real to-do and survives restart as delivered");
                Snapshot(pet,"手帐提醒",previews);
            } finally {
                app.AttachSceneTestPet(null);pet.Close();
                if(Directory.Exists(dir)){foreach(string name in Directory.GetFiles(dir)) File.Delete(name);Directory.Delete(dir);}
            }
        }

        private static void CheckJournalControls(StudioWindow studio,Companion app)
        {
            studio.ShowPage("journal");studio.Refresh();
            var root=(FrameworkElement)studio.Content;
            var freq=FindChild<ComboBox>(root,c=>AutomationProperties.GetName(c)=="手帐提醒频率");
            int before=app.State.JournalDailyLimit;
            freq.SelectedIndex=2;
            Expect(app.State.JournalDailyLimit==2,"Journal frequency is configurable in the actual notebook");
            var pause=FindChild<Button>(root,b=>Equals(b.Content,"今天先不提醒"));
            pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(Equals(pause.Content,"恢复今天的提醒") && app.State.JournalSkipDate==PetState.JournalDay(DateTime.Now),"Snooze-today button suppresses reminders until tomorrow");
            pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));freq.SelectedIndex=before;
            var memo=FindChild<TextBox>(root,b=>AutomationProperties.GetName(b)=="随手记");
            string previous=memo.Text;
            memo.Text="下午去花市\n把书还给小满";memo.Select(0,5);
            var add=FindChild<Button>(root,b=>Equals(b.Content,"选中文字加入待办"));
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var task=app.State.Tasks.Last();
            Expect(task.Text=="下午去花市" && memo.Text.Contains("小满") && task.AddedUtc>0,"Selecting a note passage creates a task and preserves the note");
            FindChild<Button>(root,b=>AutomationProperties.GetName(b)=="这项不提醒："+task.Text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(task.SkipReminders && FindChild<Button>(root,b=>AutomationProperties.GetName(b)=="恢复提醒："+task.Text)!=null,"An individual to-do can be silenced and restored");
            app.RemoveTask(task.Id);memo.Text=previous;studio.Refresh();
        }
    }
}
