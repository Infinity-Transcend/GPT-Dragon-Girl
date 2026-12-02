using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace Lunaria
{
    internal enum DeskActivity { None, Steady, Pointer, Still, Returned }

    // One previous point and ten categorical samples, never an input stream.
    internal sealed class DeskActivityReader
    {
        readonly DeskActivity[] recent = new DeskActivity[10];
        int next, count, lastX, lastY;
        uint lastInput;
        bool hasInput;
        double previousIdle;
        DateTime sampled, returnedAt;

        internal void Clear()
        {
            Array.Clear(recent, 0, recent.Length);
            next = count = lastX = lastY = 0;
            lastInput = 0; hasInput = false; previousIdle = 0;
            sampled = returnedAt = DateTime.MinValue;
        }

        internal DeskActivity Observe(DateTime now, uint inputTick, double idleSeconds, int x, int y)
        {
            TimeSpan gap = now - sampled;
            if (sampled == DateTime.MinValue || gap.TotalSeconds < 0 || gap.TotalSeconds > 18) {
                Clear();
            } else {
                bool freshInput = inputTick != lastInput && idleSeconds < 9;
                long movement = Math.Abs((long)x - lastX) + Math.Abs((long)y - lastY);
                DeskActivity sample = DeskActivity.None;
                if (freshInput) {
                    if (hasInput && previousIdle >= 150 && previousIdle < 690) returnedAt = now;
                    hasInput = true;
                    if (movement >= 34) sample = DeskActivity.Pointer;
                    else if (movement <= 7) sample = DeskActivity.Steady;
                }
                recent[next] = sample;
                next = (next + 1) % recent.Length;
                count = Math.Min(count + 1, recent.Length);
            }
            sampled = now; lastInput = inputTick; previousIdle = idleSeconds;
            lastX = x; lastY = y;
            // Give a returning person a moment to settle. Longer absences belong to the
            // existing welcome-back greeting.
            if (returnedAt != DateTime.MinValue) {
                double since = (now - returnedAt).TotalSeconds;
                if (since > 42) returnedAt = DateTime.MinValue;
                else if (since >= 10 && idleSeconds < 20) return DeskActivity.Returned;
            }
            if (!hasInput || count < recent.Length) return DeskActivity.None;
            if (idleSeconds >= 45 && idleSeconds <= 135) return DeskActivity.Still;
            if (idleSeconds > 8) return DeskActivity.None;
            int still = 0, moving = 0;
            foreach (DeskActivity sample in recent) {
                if (sample == DeskActivity.Steady) still++;
                if (sample == DeskActivity.Pointer) moving++;
            }
            if (still >= 7 && moving <= 1) return DeskActivity.Steady;
            return moving >= 6 && still <= 2 ? DeskActivity.Pointer : DeskActivity.None;
        }
    }

    internal sealed class DeskResponsePacing
    {
        readonly Random random;
        readonly DateTime[] nextKind = new DateTime[5];
        readonly Queue<DateTime> recent = new Queue<DateTime>(3);
        DateTime next, nextChance;
        internal DeskResponsePacing(Random random, DateTime now)
        {
            this.random = random;
            next = now.AddSeconds(random.Next(110, 191));
        }
        internal bool TryOffer(DateTime now, DeskActivity kind)
        {
            if (kind == DeskActivity.None || now < next || now < nextChance || now < nextKind[(int)kind]) return false;
            while (recent.Count > 0 && (now - recent.Peek()).TotalHours >= 1) recent.Dequeue();
            if (recent.Count >= 3) return false;
            nextChance = now.AddSeconds(random.Next(70, 141));
            if (random.Next(100) >= (kind == DeskActivity.Returned ? 53 : 38)) return false;
            next = now.AddMinutes(random.Next(12, 19));
            nextKind[(int)kind] = now.AddMinutes(random.Next(31, 47));
            recent.Enqueue(now);
            return true;
        }
    }

    public sealed partial class Companion
    {
        [DllImport("user32.dll", EntryPoint="GetCursorPos")]
        static extern bool AwarenessCursor(out System.Drawing.Point point);
        [StructLayout(LayoutKind.Sequential)]
        struct AwarenessRect { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", EntryPoint="GetWindowRect")]
        static extern bool AwarenessBounds(IntPtr window, out AwarenessRect bounds);
        [DllImport("user32.dll", EntryPoint="GetForegroundWindow")]
        static extern IntPtr AwarenessForeground();
        [DllImport("user32.dll", EntryPoint="GetShellWindow")]
        static extern IntPtr AwarenessShell();
        [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="FindWindowExW", ExactSpelling=true)]
        static extern IntPtr FindShellSurface(IntPtr parent, IntPtr after, string knownClass, string title);

        internal static bool DesktopAcceptsAwareness()
        {
            bool absent;
            return DesktopAcceptsAwareness(out absent);
        }
        static bool DesktopAcceptsAwareness(out bool absent)
        {
            absent = false;
            int state;
            if (SHQueryUserNotificationState(out state) != 0) return false;
            absent = state == 1;
            if (state != 5 && state != 7) return false;
            return WindowAllowsAwareness(AwarenessForeground());
        }
        static bool WindowAllowsAwareness(IntPtr foreground)
        {
            if (foreground == IntPtr.Zero) return false;
            if (foreground == AwarenessShell()) return true;
            AwarenessRect window;
            if (!AwarenessBounds(foreground, out window)) return false;
            var bounds = Forms.Screen.FromHandle(foreground).Bounds;
            if (window.Left > bounds.Left + 1 || window.Top > bounds.Top + 1 ||
                window.Right < bounds.Right - 1 || window.Bottom < bounds.Bottom - 1) return true;
            // Explorer may split the wallpaper and desktop icons into WorkerW surfaces.
            IntPtr worker = IntPtr.Zero;
            for (int i = 0; i < 16; i++) {
                worker = FindShellSurface(IntPtr.Zero, worker, "WorkerW", null);
                if (worker == IntPtr.Zero) break;
                if (worker == foreground) return true;
            }
            return false;
        }

        readonly DeskActivityReader deskActivity = new DeskActivityReader();
        DeskResponsePacing deskPacing;
        DeskReactionDeck deskReactions;
        DateTime nextAwarenessPoll, ambientQuietUntil;
        bool? awarenessSetting;

        internal void ApplyDeskAwarenessSetting()
        {
            if (awarenessSetting == State.DeskAwareness) return;
            awarenessSetting = State.DeskAwareness;
            deskActivity.Clear();
            deskPacing = null;
            deskReactions = null;
            nextAwarenessPoll = DateTime.MinValue;
        }

        internal void TickDeskAwareness()
        {
            ApplyDeskAwarenessSetting();
            if (!State.DeskAwareness) { TickDeskGreeting(); return; }
            if (pet == null || quitting) return;
            DateTime now = DateTime.UtcNow;
            if (now < nextAwarenessPoll) return;
            nextAwarenessPoll = now.AddSeconds(5);
            if (!pet.IsVisible || State.Quiet || State.Sleeping || FocusStatus != "idle" || ArcadeEngaged ||
                alarmNotice != null || (studio != null && studio.IsKeyboardFocusWithin) ||
                EchoEncounterActive || SceneRunning) {
                DiscardDeskObservation(now, false);
                return;
            }
            bool absent;
            if (!DesktopAcceptsAwareness(out absent)) {
                DiscardDeskObservation(now, absent);
                return;
            }
            var input = new IdleSample { Size = 8 };
            System.Drawing.Point point;
            if (!GetLastInputInfo(ref input) || !AwarenessCursor(out point)) {
                DiscardDeskObservation(now, false);
                return;
            }
            var kind = deskActivity.Observe(now, input.Time, unchecked((uint)Environment.TickCount - input.Time) / 1000.0, point.X, point.Y);
            if (deskPacing == null) deskPacing = new DeskResponsePacing(rng, now);
            DateTime previousAmbient = nextAmbient;
            TickDeskGreeting();
            if (nextAmbient != previousAmbient) ambientQuietUntil = now.AddMinutes(8);
            ConsiderDeskResponse(now, kind);
        }

        void DiscardDeskObservation(DateTime now, bool absent)
        {
            deskActivity.Clear();
            // A long full-screen session is not a long absence. Leave the existing
            // welcome-back clock untouched only when Windows actually reports away.
            if (!absent) { previousSample = now; away = false; }
        }

        void ConsiderDeskResponse(DateTime now, DeskActivity kind)
        {
            if (State.ActionFrequency==0 || pet.Flying || !pet.CanOfferHello || SceneRunning || now < ambientQuietUntil ||
                (now - lastDeskGreeting).TotalMinutes < 8 || !deskPacing.TryOffer(now, kind)) return;
            if (deskReactions == null) deskReactions = new DeskReactionDeck(rng);
            var response = deskReactions.Draw(kind);
            string words=response.Words;
            if(words!=null && State.MatureForm && voice.IsGesture(response.Pose)) words=voice.Line(response.Pose);
            pet.Say(words,response.Pose);
            nextAmbient = now.AddMinutes(rng.Next(12, 20));
            lastDeskGreeting = now;
        }
    }
}
