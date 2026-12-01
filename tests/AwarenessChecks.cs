using System;
using System.Collections.Generic;
using System.Linq;

namespace Lunaria
{
    internal static partial class Checks
    {
        private static void CheckDeskAwareness()
        {
            DateTime start = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
            var reader = new DeskActivityReader();
            DeskActivity kind = DeskActivity.None;
            for (int i = 0; i <= 13; i++) {
                kind = reader.Observe(start.AddSeconds(5*i), (uint)(i+1), .2, 130+i%2, 85);
                if (i < 10 && kind != DeskActivity.None) throw new Exception("A single input burst produced a reaction");
            }
            Expect(kind == DeskActivity.Steady, "Sustained input with a stationary pointer can earn a quiet companion gesture");
            for (int i = 14; i <= 26; i++)
                kind = reader.Observe(start.AddSeconds(5*i), (uint)(i+1), 1, i%2 == 0 ? -360 : 80, 85);
            Expect(kind == DeskActivity.Pointer, "Repeated pointer travel selects a different mood across signed screen coordinates");

            uint stamp = 27;
            for (int i = 1; i <= 35; i++) {
                kind = reader.Observe(start.AddSeconds(130 + 5*i), stamp, 5*i, 80, 85);
                if (i == 14) Expect(kind == DeskActivity.Still, "A pause after real activity permits a still, mainly silent response");
                if (i > 27 && kind != DeskActivity.None) throw new Exception("Reaction continued during a long absence");
            }
            for (int i = 1; i <= 3; i++)
                kind = reader.Observe(start.AddSeconds(305 + 5*i), ++stamp, .2, 70, 85);
            Expect(kind == DeskActivity.Returned, "Brief returns wait for the person to settle, then have their own response");
            for (int i = 1; i <= 145; i++)
                reader.Observe(start.AddSeconds(320 + i*5), stamp, 5*i, 70, 85);
            for (int i = 1; i <= 3; i++)
                kind = reader.Observe(start.AddSeconds(1045 + i*5), ++stamp, .1, 70, 85);
            Expect(kind == DeskActivity.None, "Long absences leave the existing welcome-back greeting in charge");
            reader.Clear();
            for (int i = 0; i <= 20; i++)
                kind = reader.Observe(start.AddSeconds(i*5), 100, 60+i*5, 420, 300);
            Expect(kind == DeskActivity.None, "Idle startup and discarded samples never imply reading or a return");
            for (int i = 21; i <= 35; i++)
                kind = reader.Observe(start.AddSeconds(i*5), (uint)(i+101), 1, 100, 100);
            kind = reader.Observe(start.AddHours(7), 3305, .1, 100, 100);
            Expect(kind == DeskActivity.None, "Resume after a clock gap requires fresh observation");
            reader.Clear();
            for (int i = 0; i <= 20; i++)
                kind = reader.Observe(start.AddSeconds(i*5), (uint)(i+1), 0, (i%4)*24, 300);
            Expect(kind == DeskActivity.None, "An ambiguous mix of small movements earns no activity label");

            bool skipped = false, offered = false;
            var activities = new[] { DeskActivity.Steady, DeskActivity.Pointer, DeskActivity.Still, DeskActivity.Returned };
            for (int seed = 0; seed < 16; seed++) {
                var pacing = new DeskResponsePacing(new Random(seed), start);
                var previous = new Dictionary<DeskActivity,DateTime>();
                var accepted = new List<DateTime>();
                if (pacing.TryOffer(start, DeskActivity.Steady)) throw new Exception("Startup should settle first");
                for (int i = 0; i < 360; i++) {
                    DateTime at = start.AddMinutes(4+i);
                    var activity = activities[i%4];
                    bool picked = pacing.TryOffer(at, activity);
                    if (i == 0) { skipped |= !picked; offered |= picked; }
                    if (!picked) continue;
                    if (accepted.Count > 0 && (at-accepted.Last()).TotalMinutes < 12) throw new Exception("Global cooldown failed");
                    if (accepted.Count(t => (at-t).TotalMinutes < 60) >= 3) throw new Exception("Hourly cap failed");
                    DateTime last;
                    if (previous.TryGetValue(activity,out last) && (at-last).TotalMinutes < 31) throw new Exception("Per-mood cooldown failed");
                    previous[activity] = at; accepted.Add(at);
                }
                if (accepted.Count < 2) throw new Exception("No reachable activity responses");
            }
            Expect(skipped && offered, "Eligible moments may pass, with 12-minute global spacing, per-mood cooldowns and a rolling hourly cap");
            var deck = new DeskReactionDeck(new Random(673));
            foreach (var activity in activities) {
                int silent = 0;
                string previous = null;
                for (int round = 0; round < 16; round++) {
                    var poses = new HashSet<string>();
                    for (int n = 0; n < 5; n++) {
                        var reaction = deck.Draw(activity);
                        if (!poses.Add(reaction.Pose) || previous == reaction.Pose) throw new Exception("Pose deck repeated a gesture");
                        if (typeof(Companion).Assembly.GetManifestResourceInfo("art."+reaction.Pose+".png") == null)
                            throw new Exception("Missing companion response artwork: "+reaction.Pose);
                        previous = reaction.Pose;
                        if (reaction.Words == null) silent++;
                    }
                }
                if (silent < 30 || silent >= 80) throw new Exception("Expected both gentle silent poses and occasional spoken ones");
            }
            Expect(true, "Twenty context-specific gesture choices rotate without immediate repeats and usually remain silent");
        }
    }
}
