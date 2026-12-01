using System;
using System.Collections.Generic;
using System.Linq;

namespace Lunaria
{
    public sealed class CalendarEntry
    {
        public string Id, Title;
        public long StartDay, ActivatedUtc, LastDay, SnoozeUtc, PendingUtc;
        public int Minute = -1, Repeat;
        public bool Enabled = true, Missed;
    }

    public partial class PetState
    {
        public List<CalendarEntry> CalendarEntries = new List<CalendarEntry>();

        internal void NormalizePlanner()
        {
            if (CalendarEntries == null) CalendarEntries = new List<CalendarEntry>();
            var keys = new HashSet<string>();
            CalendarEntries.RemoveAll(entry => entry == null || string.IsNullOrWhiteSpace(entry.Title) ||
                !Planner.ValidDay(entry.StartDay) || entry.Minute < -1 || entry.Minute >= 1440);
            foreach (var entry in CalendarEntries) {
                if (string.IsNullOrEmpty(entry.Id) || !keys.Add(entry.Id)) {
                    entry.Id = Guid.NewGuid().ToString("N"); keys.Add(entry.Id);
                }
                if (entry.Repeat < 0 || entry.Repeat >= Planner.Cadences.Length || entry.Minute < 0) entry.Repeat = 0;
                if (!Planner.ValidDay(entry.LastDay)) entry.LastDay = 0;
                if (!Planner.ValidTime(entry.ActivatedUtc)) entry.ActivatedUtc = 0;
                if (!Planner.ValidTime(entry.PendingUtc) || !entry.Enabled) entry.PendingUtc = 0;
                if (!Planner.ValidTime(entry.SnoozeUtc) || !entry.Enabled) entry.SnoozeUtc = 0;
            }
        }
    }

    internal static class Planner
    {
        internal static readonly string[] Cadences = { "一次", "每天", "周一至周五", "周六和周日" };
        internal const long Catchup = 12 * TimeSpan.TicksPerHour;

        internal static bool ValidTime(long ticks) { return ticks >= 0 && ticks <= DateTime.MaxValue.Ticks; }
        internal static bool ValidDay(long ticks) { return ticks > 0 && ValidTime(ticks) && ticks % TimeSpan.TicksPerDay == 0; }
        internal static string Clock(int minute) { return string.Format("{0:00}:{1:00}", minute / 60, minute % 60); }

        internal static bool OnDay(CalendarEntry e, DateTime day)
        {
            if (day.Date.Ticks < e.StartDay) return false;
            if (e.Repeat == 0) return day.Date.Ticks == e.StartDay;
            bool weekend = day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;
            return e.Repeat == 1 || (e.Repeat == 2 && !weekend) || (e.Repeat == 3 && weekend);
        }

        // A spring-forward alarm rings at the first valid minute. For a repeated
        // wall-clock minute choose its first instant and record the local date.
        internal static long UtcDue(DateTime day, int minute, TimeZoneInfo zone)
        {
            var wall = DateTime.SpecifyKind(day.Date.AddMinutes(minute), DateTimeKind.Unspecified);
            while (zone.IsInvalidTime(wall)) wall = wall.AddMinutes(1);
            if (zone.IsAmbiguousTime(wall))
                return new DateTimeOffset(wall, zone.GetAmbiguousTimeOffsets(wall).Max()).UtcDateTime.Ticks;
            return TimeZoneInfo.ConvertTimeToUtc(wall, zone).Ticks;
        }

        internal static long Next(CalendarEntry e, DateTime utcNow, TimeZoneInfo zone)
        {
            if (!e.Enabled || e.Minute < 0) return 0;
            if (e.SnoozeUtc != 0) return e.SnoozeUtc;
            var today = TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone).Date;
            var day = new DateTime(Math.Max(today.Ticks, e.StartDay));
            for (int i = 0; i < 8; i++) {
                if (OnDay(e, day) && day.Ticks > e.LastDay) {
                    long due = UtcDue(day, e.Minute, zone);
                    if (due >= utcNow.Ticks && due >= e.ActivatedUtc) return due;
                }
                if (day >= DateTime.MaxValue.Date || e.Repeat == 0) break;
                day = day.AddDays(1);
            }
            return 0;
        }

        private static long DueOccurrence(CalendarEntry e, DateTime utcNow, TimeZoneInfo zone, out DateTime day)
        {
            day = e.Repeat == 0 ? new DateTime(e.StartDay) : TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone).Date;
            for (int i = 0; i < 8 && day.Ticks >= e.StartDay && day.Ticks > e.LastDay; i++) {
                if (OnDay(e, day)) {
                    long candidate = UtcDue(day, e.Minute, zone);
                    if (candidate <= utcNow.Ticks) return candidate;
                }
                if (e.Repeat == 0) break;
                day = day.AddDays(-1);
            }
            return 0;
        }

        internal static bool Advance(CalendarEntry e, DateTime utcNow, TimeZoneInfo zone, out bool alert)
        {
            alert = false;
            if (e.Minute < 0 || !e.Enabled) return false;
            long now = utcNow.Ticks;
            if (e.SnoozeUtc > now) return false;
            DateTime day;
            long regular = DueOccurrence(e,utcNow,zone,out day);
            bool consumedOccurrence = regular != 0;
            if (consumedOccurrence) {
                e.LastDay = day.Ticks;
                if (regular < e.ActivatedUtc) regular = 0;
            }
            long due = Math.Max(regular,e.SnoozeUtc);
            e.SnoozeUtc = 0;
            if (due == 0) return consumedOccurrence;
            e.Missed = now - due > Catchup;
            if (e.Missed) {
                if (e.Repeat == 0) e.Enabled = false;
                return true;
            }
            e.PendingUtc = due;
            alert = true; return true;
        }

        internal static CalendarEntry New(string title, DateTime day, int minute, int cadence, DateTime utcNow, TimeZoneInfo zone)
        {
            title = CleanTitle(title);
            if (minute < -1 || minute >= 1440 || cadence < 0 || cadence >= Cadences.Length || !ValidDay(day.Date.Ticks))
                throw new ArgumentException("请检查日期和时间。");
            var e = new CalendarEntry { Id = Guid.NewGuid().ToString("N"), Title = title,
                StartDay = day.Date.Ticks, Minute = minute, Repeat = minute < 0 ? 0 : cadence, ActivatedUtc = utcNow.Ticks };
            if (minute >= 0 && Next(e, utcNow, zone) == 0) throw new ArgumentException("这个时刻已经过去了，请选一个未来的时间。");
            return e;
        }

        private static string CleanTitle(string title)
        {
            title = (title ?? "").Trim();
            if (title.Length == 0) throw new ArgumentException("先写下想记的事吧。");
            return title;
        }

        internal static CalendarEntry Edit(CalendarEntry entry, string title, DateTime day, int minute, int cadence,
            bool activate, DateTime utcNow, TimeZoneInfo zone)
        {
            if (!activate && entry.StartDay == day.Date.Ticks && entry.Minute == minute &&
                entry.Repeat == (minute < 0 ? 0 : cadence)) {
                entry.Title = CleanTitle(title);
                return entry;
            }
            var revised = New(title, day, minute, cadence, utcNow, zone);
            revised.Id = entry.Id;
            revised.Enabled = activate || entry.Enabled || minute < 0 || entry.Minute < 0;
            return revised;
        }

        internal static void Acknowledge(CalendarEntry e, bool later, DateTime utcNow)
        {
            if (e.PendingUtc == 0) return;
            e.PendingUtc = 0;
            e.SnoozeUtc = later ? utcNow.AddMinutes(5).Ticks : 0;
            if (!later && e.Repeat == 0) e.Enabled = false;
        }

        internal static bool Toggle(CalendarEntry e, DateTime utcNow, TimeZoneInfo zone)
        {
            if (e.Minute < 0) return false;
            if (e.Enabled) {
                e.Enabled = false; e.PendingUtc = e.SnoozeUtc = 0; return true;
            }
            e.Enabled = true;
            if (Next(e, utcNow, zone) == 0) { e.Enabled = false; return false; }
            e.ActivatedUtc = utcNow.Ticks; e.Missed = false;
            return true;
        }
    }
}
