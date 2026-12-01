using System;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Lunaria
{
    public partial class PetState
    {
        public int JournalDailyLimit = 1;
        public int JournalCountDate, JournalCount, JournalSkipDate;
        public long LastJournalUtc, NoteEditedUtc, NoteMentionedUtc;
        public bool RemindAboutNote = true;

        internal void NormalizeJournalReminders()
        {
            JournalDailyLimit = Math.Max(0, Math.Min(2, JournalDailyLimit));
            JournalCount = Math.Max(0, Math.Min(2, JournalCount));
            // A clock correction must not suppress a whole year's reminders.
            long now = DateTime.UtcNow.Ticks;
            LastJournalUtc = Math.Max(0, Math.Min(now, LastJournalUtc));
            NoteEditedUtc = Math.Max(0, Math.Min(now, NoteEditedUtc));
            NoteMentionedUtc = Math.Max(0, Math.Min(now, NoteMentionedUtc));
            foreach (var task in Tasks) {
                task.AddedUtc = Math.Max(0, Math.Min(now, task.AddedUtc));
                task.MentionedUtc = Math.Max(0, Math.Min(now, task.MentionedUtc));
            }
        }

        internal static int JournalDay(DateTime local)
        {
            return local.Year * 10000 + local.Month * 100 + local.Day;
        }

        internal void EditJournalNote(string text, DateTime utc)
        {
            if (string.Equals(Note, text, StringComparison.Ordinal)) return;
            Note = text;
            NoteEditedUtc = utc.Ticks;
        }

        // Call only when a bubble can actually be delivered. Persist the budget together
        // with the chosen entry so restarting, unlocking or changing the limit never replays it.
        internal bool TakeJournalReminder(DateTime utc, DateTime local, out PetTask chosen)
        {
            chosen = null;
            int today = JournalDay(local);
            if (JournalDailyLimit == 0 || JournalSkipDate == today || local.Hour < 9 || local.Hour >= 21 ||
                (JournalCountDate == today && JournalCount >= JournalDailyLimit) ||
                utc.Ticks - LastJournalUtc < TimeSpan.FromHours(4).Ticks) return false;

            long mature = utc.AddMinutes(-45).Ticks, repeat = utc.AddDays(-3).Ticks;
            var task = Tasks.Where(t => !t.Done && !t.SkipReminders && t.AddedUtc <= mature && t.MentionedUtc <= repeat)
                .OrderBy(t => t.MentionedUtc).ThenBy(t => t.AddedUtc).ThenBy(t => t.Id).FirstOrDefault();
            bool noteDue = RemindAboutNote && !string.IsNullOrWhiteSpace(Note) && NoteEditedUtc <= mature &&
                NoteMentionedUtc <= repeat && (NoteMentionedUtc == 0 || NoteEditedUtc > NoteMentionedUtc);
            bool chooseNote = noteDue && (task == null || NoteMentionedUtc < task.MentionedUtc ||
                (NoteMentionedUtc == task.MentionedUtc && NoteEditedUtc < task.AddedUtc));
            if (chooseNote) NoteMentionedUtc = utc.Ticks;
            else if (task != null) { chosen = task; task.MentionedUtc = utc.Ticks; }
            else return false;

            JournalCount = (JournalCountDate == today ? JournalCount : 0) + 1;
            JournalCountDate = today;
            LastJournalUtc = utc.Ticks;
            return true;
        }
    }

    internal sealed partial class DragonVoice
    {
        private static readonly string[] TaskNotes = Lines("我把「{0}」那一页夹好了。你方便时再翻。|手帐上还留着「{0}」。要和我一起看看吗？|「{0}」旁边有颗小星星，是我替你做的记号。|翻页碰见了「{0}」。今天想做的话，我陪你。|给你递张小纸条，上面是「{0}」。现在忙也可以晚些看。|我替你看住了「{0}」这行，什么时候动笔都好。|手帐摊到了「{0}」。你有空时，我们再接着这一页。|要看看「{0}」吗？我连勾选的小方框都画好啦。");
        private static readonly string[] MemoNotes = Lines("你上次写的随手记，我夹了枚纸月亮。有空要翻回那页吗？|手帐里那段随手记还在。我把书递给你，慢慢看。|还记得上次写下的那几行吗？我替你留着页码。|给你的随手记夹了片叶子。想回看的时候，点我这里就好。");

        internal string JournalLine(PetTask task)
        {
            if (task == null) return Vary(MemoNotes);
            string excerpt = Regex.Replace(task.Text.Trim(), @"\s+", " ");
            var elements = new StringInfo(excerpt);
            if (elements.LengthInTextElements > 20) excerpt = elements.SubstringByTextElements(0, 19) + "…";
            return string.Format(Vary(TaskNotes), excerpt);
        }
    }

    public sealed partial class Companion
    {
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int status);
        DateTime nextJournalCheck, lastJournalCheck;
        bool TickJournalReminder()
        {
            if (pet == null || quitting) return false;
            DateTime now = DateTime.UtcNow;
            // Let return greetings happen first after sleep. Do not catch up missed prompts.
            bool resumed = lastJournalCheck != DateTime.MinValue && now - lastJournalCheck > TimeSpan.FromMinutes(8);
            lastJournalCheck = now;
            if (resumed) nextJournalCheck = now.AddMinutes(10);
            if (now < nextJournalCheck) return false;
            nextJournalCheck = now.AddMinutes(1);
            if (now - startedUtc < TimeSpan.FromMinutes(20) || now - lastDeskGreeting < TimeSpan.FromMinutes(5) ||
                State.JournalDailyLimit == 0 || !pet.IsVisible || !pet.CanOfferHello ||
                (studio != null && studio.IsKeyboardFocusWithin) || DesktopIdle() >= TimeSpan.FromMinutes(5)) return false;
            // Windows also knows about full-screen games, presentations and a locked desktop.
            int shellState;
            const int acceptsNotifications = 5;
            if (SHQueryUserNotificationState(out shellState) == 0 && shellState != acceptsNotifications) return false;
            return OfferJournalReminder(now, now.ToLocalTime());
        }

        internal bool OfferJournalReminder(DateTime now, DateTime local)
        {
            if (pet == null || State.Quiet || State.Sleeping || FocusStatus != "idle" || SceneRunning ||
                pet.Flying || ArcadeEngaged || alarmNotice != null) return false;
            PetTask chosen;
            if (!State.TakeJournalReminder(now, local, out chosen)) return false;
            Save();
            pet.SayJournalReminder(voice.JournalLine(chosen));
            nextAmbient = now.AddMinutes(12);
            lastDeskGreeting = now;
            return true;
        }
    }
}
