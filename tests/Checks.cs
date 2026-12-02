using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal static partial class Checks
    {
        private static readonly List<string> results = new List<string>();

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "app-server") return ChatRecoveryChecks.RunFakeServer();
            if (args.Length > 0 && args[0] == "--audio-probe") return CheckPlaybackDevice(args);
            string profile = Path.Combine(Path.GetTempPath(), "GPTDragonGirl-checks-" + Guid.NewGuid().ToString("N"));
            int result = 0;
            try
            {
                Directory.CreateDirectory(profile);
                if (args.Length == 1 && args[0] == "--movement-menu") {
                    new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    CheckMovementMenu(profile);
                    Console.WriteLine(string.Join(Environment.NewLine, results));
                    return 0;
                }
                var app = new Companion(profile);
                CommandsAndPersistence(app, profile);
                FocusAndCare(app, profile);
                ChatFixtures(app);
                ReleaseUpdateChecks.Run(profile,Expect);
                SharedChatBehavior(profile);
                ChatRecoveryChecks.Run(profile, Expect);
                VoiceAndMotion(app);
                TravelPersistence(profile);
                PlannerChecks.Run(profile, Expect);
                CheckJournalRules(profile);
                WeatherChecks.Run(profile, Expect);
                ChatRequests(profile);
                EmbeddedArtwork(app);
                new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                CheckNaming(profile);
                CheckMatureMotion(profile);
                CheckMatureGaze(profile);
                CheckMatureVoice(profile);
                CheckFormSwitch(profile);
                CheckMatureShared(profile);
                CheckStickerRoom(profile);
                CheckPastimeEdition(profile);
                KugouAudioChecks.Run(Expect);
                CheckReleaseSettings(profile);
                CheckTrayRestore(profile);
                CheckTouches(profile);
                CheckDragDrape(profile);
                CheckEchoes(profile);
                CheckDeskAwareness();
                CheckAmbientScenePacing(Path.Combine(profile,"ambient-scenes"));
                CheckCourtyardControls(profile);
                ChatGptWindowChecks(profile);
                CheckCodexDiscovery(profile);
                CheckInstantConnection(profile);
                NativeInstantChecks.Run(Expect);
                CheckMovementMenu(profile);
                FlightChecks.Run(app,Expect);
                CheckRoamSettings(app,profile);
                MusicAndGreetingChecks(app,profile);
                Windows(app, args.Length > 1 ? args[1] : null);
                CheckJournalDelivery(profile,args.Length > 1 ? args[1] : null);
                CheckNightTheme(app,args.Length > 1 ? args[1] : null);
                ArcadeChecks.Run(app, Expect, args.Length > 1 ? args[1] : null);
                results.Add("All checks passed.");
            }
            catch (Exception error)
            {
                results.Add("FAIL " + error);
                result = 1;
            }
            finally
            {
                try
                {
                    if (Directory.Exists(profile)) {
                        foreach (string suffix in new[] { "", ".bak", ".tmp" })
                            File.Delete(Path.Combine(profile, "companion.xml" + suffix));
                        Directory.Delete(profile);
                    }
                }
                catch (IOException error) { results.Add("FAIL Temporary profile cleanup: " + error.Message); result = 1; }
                catch (UnauthorizedAccessException error) { results.Add("FAIL Temporary profile cleanup: " + error.Message); result = 1; }
            }
            string report = string.Join(Environment.NewLine, results) + Environment.NewLine;
            Console.Write(report);
            if (args.Length > 0 && args[0] != "--movement-menu") File.WriteAllText(args[0], report, new UTF8Encoding(false));
            return result;
        }

        private static void Expect(bool value, string check)
        {
            if (!value) throw new InvalidOperationException(check);
            results.Add("PASS " + check);
        }

        private sealed class ChatTransport : HttpMessageHandler
        {
            public Uri Address;
            public string Scheme;
            public Dictionary<string, object> Body;
            public HttpStatusCode Status = HttpStatusCode.OK;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                Address = request.RequestUri;
                Scheme = request.Headers.Authorization == null ? "" : request.Headers.Authorization.Scheme;
                Body = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(await request.Content.ReadAsStringAsync());
                string raw = Address.IsLoopback ? "{\"message\":{\"content\":\"你好呀\"}}" :
                    "{\"output\":[{\"content\":[{\"type\":\"output_text\",\"text\":\"你好呀\"}]}]}";
                return new HttpResponseMessage(Status) { Content = new StringContent(raw) };
            }
        }

        private static void ChatRequests(string profile)
        {
            var handler = new ChatTransport();
            using (var client = new HttpClient(handler))
            {
                var ollama = new Companion(profile);
                ollama.State.Provider = "ollama";
                string reply = ollama.ReplyAsync("窗外下雨了", client).GetAwaiter().GetResult();
                Expect(reply == "你好呀" && handler.Address.IsLoopback && handler.Scheme == "" &&
                    !(bool)handler.Body["stream"], "Ollama builds a local non-streaming chat request and reads the reply");

                var openai = new Companion(profile);
                openai.State.Provider = "openai";
                // This disposable test process uses a synthetic key and an in-memory HTTP handler.
                Environment.SetEnvironmentVariable("OPENAI_API_KEY", "test-fixture");
                reply = openai.ReplyAsync("说个谜语", client).GetAwaiter().GetResult();
                Expect(reply == "你好呀" && handler.Scheme == "Bearer" && handler.Address.AbsoluteUri == "https://api.openai.com/v1/responses"
                    && !(bool)handler.Body["store"], "OpenAI builds an authenticated Responses request with storage disabled");
                for (int i = 0; i < 7; i++) openai.ReplyAsync("再讲一个", client).GetAwaiter().GetResult();
                Expect(((System.Collections.ICollection)handler.Body["input"]).Count == 13, "AI context is bounded to six earlier exchanges plus the current message");
                handler.Status = (HttpStatusCode)429;
                Expect(openai.ReplyAsync("继续", client).GetAwaiter().GetResult().Contains("额度"), "AI rate-limit response is actionable");
            }
        }

        private static void SharedChatBehavior(string profile)
        {
            string id = Guid.NewGuid().ToString("D");
            Expect(Companion.NormalizeThreadId("codex://threads/" + id) == id, "Deep link resolves to exact thread UUID");
            Expect(Companion.NormalizeThreadId("https://example.org/" + id) == null, "Other sites cannot be selected as a shared thread");
            var bound = new Companion(profile);
            bound.BindSharedChat(id);
            var reopened = new Companion(profile);
            Expect(reopened.State.Provider == "codex" && reopened.State.LinkedThread == id, "Existing profile can bind and restore the chosen Codex thread");
            Expect(Companion.ComposePetMessage("你好",true).Contains(DragonVoice.Instructions), "First shared pet message carries the authored dragon persona");
            const string content = "看上一条的例子\n第二行";
            Expect(Companion.UserFacingText(Companion.ComposePetMessage(content,false)) == content, "Shared history unwraps the pet voice header without altering user text");
            string contextual = Companion.ComposePetMessage(content,false,reopened.CareContext());
            Expect(contextual.Contains("精力" + reopened.State.Energy) && contextual.Contains("饱腹感" + reopened.State.Fullness) &&
                contextual.Contains("亲密度" + reopened.State.Bond) && Companion.UserFacingText(contextual) == content,
                "Only the companion envelope carries the current three meter values");
            Expect(Companion.UserFacingText("【来自 GPT 娘桌宠】\r\n旧版问候\r\n\r\n你好") == "你好", "Earlier pet messages remain readable after rename");
            Expect(Companion.ComposePetMessage("你好",false).Contains("龙娘") && new Companion(profile).Reply("你叫什么名字").Contains("龙娘"), "Shared and offline replies use the chosen character name");
            Expect(Companion.UserFacingText("普通消息\n\n你好") == "普通消息\n\n你好", "Messages written directly in Codex stay intact");
            var items = new List<SharedLine> {
                new SharedLine { Id = "old", Role = "user", Text = Companion.ComposePetMessage("你好",true) },
                new SharedLine { Id = "web", Role = "user", Text = "你好" }
            };
            Expect(Companion.FindDelivery(items,"old","fixture","你好") == null, "Old or unwrapped matching messages do not confirm a fresh pet send");
            items.Add(new SharedLine { Id = "new", ClientId = "fixture", Role = "user", Text = Companion.ComposePetMessage("你好",false) });
            Expect(Companion.FindDelivery(items,"web","fixture","你好").Id == "new", "Queued delivery matches its original client identifier");
            Expect(Companion.FindDelivery(items,"web","","你好").Id == "new", "Desktop send receipt matches a new pet-authored user item");
            reopened.State.Provider = "local"; reopened.Save();
        }

        private static void VoiceAndMotion(Companion app)
        {
            var voice = new DragonVoice(new Random(17));
            var all = new HashSet<string>();
            foreach (int hour in new[] { 2,8,12,15,19,23 })
            {
                string last = "";
                for (int i = 0; i < 12; i++) { last = voice.Greeting(hour); all.Add(last); }
                if (last == voice.Greeting(hour)) throw new Exception("Greeting repeated across two decks");
            }
            Expect(all.Count == 72, "All 72 daypart greetings appear before any in-group repeats");
            var gestures = new HashSet<string>();
            foreach (string key in DragonVoice.GestureKeys)
                for (int i = 0; i < 8; i++) gestures.Add(app.PerformGesture(key));
            Expect(gestures.Count == 176+21*4, "Original gesture reactions and 84 new contextual lines remain distinct and playable");
            VerifyCareReactions(voice);
            Expect(gestures.Contains(app.Reply("请折一只纸鹤吧！")), "Offline natural-language request performs the gesture");
            var routesRead = new HashSet<string>();
            for (int side = 0; side < 2; side++) {
                for (int i = 0; i < FiresideStory.Shelf.Length; i++) {
                    string opening = app.Reply("讲个故事");
                    var book = Array.Find(FiresideStory.Shelf, item => opening.Contains(item.Title));
                    Expect(book != null && opening.Contains(book.Opening), "Story introduction includes the selected title and opening");
                    StoryPath path = book.Paths[side];
                    string ending = app.Reply(side == 0 ? "我选" + path.Label : "第二个！");
                    Expect(ending.Contains(path.Ending) && app.Reply("后来呢？") == path.Postscript && routesRead.Add(path.Postscript),
                        "Chosen route has its matching ending and postscript / " + path.Label);
                }
            }
            app.Reply("讲个睡前故事");
            app.Reply("几点了");
            Expect(app.Reply("继续").Contains("离线"), "A local command ends the previous offline story context");
            GroundedWalk(app);
        }

        private static void GroundedWalk(Companion app)
        {
            var body = app.Art("walk-body");
            var near = app.Art("walk-near");
            var frames = WalkCycle.Render(body, app.Art("walk-far"), near);
            var poses = new HashSet<string>();
            foreach (var frame in frames) poses.Add(Digest(Pixels(frame)));
            Expect(poses.Count == 48 && WalkCycle.FrameAt(1) == 0, "48 distinct registered gait samples repeat seamlessly");
            for (int i = 0; i < 8; i++) {
                var active = Pixels(frames[i * frames.Length / 8]);
                var still = Pixels(app.Art("walk-" + i));
                bool same = active.Length == still.Length;
                for (int j = 3; same && j < active.Length; j += 4) same = active[j] == still[j];
                Expect(same, "Gallery artwork matches the production walk silhouette / " + i);
            }
            // Inspect actual articulated shoe pixels independently of the dress.
            int w = body.PixelWidth, h = body.PixelHeight;
            var clear = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, new byte[w*h*4], w*4);
            var shoe = WalkCycle.Render(clear, clear, near);
            var farShoe = WalkCycle.Render(clear, app.Art("walk-far"), clear);
            double minGap = w, maxGap = -w, smallestGap = w;
            double minWorld = w, maxWorld = 0;
            int lowest = 0, highest = h, contactSlope = 0, toeOffSlope = 0;
            for (int i = 0; i < shoe.Length; i++) {
                double phase = (double)i / shoe.Length;
                var front = new SoleOutline(shoe[i]);
                var rear = new SoleOutline(farShoe[i]);
                double gap = front.Center - rear.Center;
                minGap = Math.Min(minGap, gap);
                maxGap = Math.Max(maxGap, gap);
                smallestGap = Math.Min(smallestGap, Math.Abs(gap));
                lowest = Math.Max(lowest, front.Bottom);
                highest = Math.Min(highest, front.Bottom);
                if (phase >= .13 && phase <= .34) {
                    double world = phase * WalkCycle.Stride + front.Center;
                    minWorld = Math.Min(minWorld, world);
                    maxWorld = Math.Max(maxWorld, world);
                }
                if (i == 0) contactSlope = front.Toe - front.Heel;
                if (i == (int)Math.Round(.55 * shoe.Length)) toeOffSlope = front.Toe - front.Heel;
            }
            Expect(minGap < -10 && maxGap > 10 && smallestGap < 4,
                "The two feet exchange the lead and pass beneath the body on a narrow track");
            Expect(maxWorld - minWorld < .25 && lowest - highest >= 2 && lowest - highest <= 6,
                "Flat supporting sole is locked to the desktop and both shoes remain close to the floor");
            Expect(toeOffSlope - contactSlope >= 3,
                "The leading toe lowers onto the ground and the heel lifts before toe-off");
            Expect(Math.Abs(WalkCycle.PhaseAt(1 + WalkCycle.Period / 2, 4) - WalkCycle.PhaseAt(1, 4) - .5) < .0001 &&
                WalkCycle.PhaseAt(WalkCycle.Duration(4), 4) == 4 && WalkCycle.Period / 2 >= .8,
                "A relaxed half-step lasts 0.82 seconds at cruise and brakes to the final foot contact");
        }

        private struct SoleOutline
        {
            internal int Bottom, Heel, Toe;
            internal double Center;

            internal SoleOutline(BitmapSource sprite)
            {
                int w = sprite.PixelWidth, h = sprite.PixelHeight;
                byte[] pixels = Pixels(sprite);
                int xmin = w, xmax = 0;
                double sum = 0, mass = 0;
                Bottom = Heel = Toe = 0;
                for (int y = h - 22; y < h; y++) for (int x = 0; x < w; x++) {
                    int alpha = pixels[(y*w+x)*4+3];
                    sum += x*alpha;
                    mass += alpha;
                    if (alpha < 128) continue;
                    Bottom = Math.Max(Bottom,y);
                    xmin = Math.Min(xmin,x); xmax = Math.Max(xmax,x);
                }
                Center = sum / mass;
                for (int y = h - 22; y <= Bottom; y++) for (int x = xmin; x <= xmax; x++) {
                    if (pixels[(y*w+x)*4+3] < 128) continue;
                    if (x <= xmin + (xmax-xmin)*.30) Heel = y;
                    if (x >= xmin + (xmax-xmin)*.70) Toe = y;
                }
            }
        }

        private static void CommandsAndPersistence(Companion app, string profile)
        {
            app.AddTask("  ");
            Expect(app.State.Tasks.Count == 0, "Blank tasks are ignored");
            app.ReplyAsync("待办：给花浇水").GetAwaiter().GetResult();
            app.Reply("记一件事: 读书");
            Expect(app.State.Tasks.Count == 2 && app.Reply("我的待办").Contains("读书"), "Journal commands create and list tasks");
            app.ToggleTask(app.State.Tasks[0].Id);
            Expect(!app.Reply("待办").Contains("浇水"), "Completed tasks are excluded from pending list");
            app.RemoveTask(app.State.Tasks[1].Id);
            app.State.Note = "明天见 ♡\r\n记得喝水";
            app.Save();
            var copy = new Companion(profile).State;
            Expect(copy.Tasks.Count == 1 && copy.Tasks[0].Done && copy.Note == app.State.Note, "Note and task state survive restart");
            app.Save();
            File.WriteAllText(Path.Combine(profile, "companion.xml"), "<incomplete");
            Expect(new Companion(profile).State.Note == app.State.Note, "Backup restores last saved journal after torn primary file");
            app.Save();
            Expect(app.Reply("现在几点").Contains(":"), "Offline time command");
            Expect(app.Reply("专注 181 分钟").Contains("180") && app.FocusStatus == "idle", "Out-of-range command leaves clock idle");
            app.State.Provider = "ollama";
            app.ReplyAsync("待办：散步").GetAwaiter().GetResult();
            Expect(app.State.Tasks.Count == 2, "Provider mode still executes local commands offline");
            app.State.Provider = "local";
        }

        private static void FocusAndCare(Companion app, string profile)
        {
            app.Act("sleep");
            Expect(app.State.Sleeping, "Sleep interaction persists state");
            app.Reply("开始专注 25 分钟");
            long deadline = app.State.FocusEndUtc;
            Expect(app.FocusStatus == "running" && !app.State.Sleeping && new Companion(profile).State.FocusEndUtc == deadline, "Focus starts, wakes pet and restores exact deadline after restart");
            app.Reply("专注 10 分钟");
            Expect(app.State.FocusEndUtc == deadline && app.State.FocusLength == 25, "Duplicate start preserves active clock");
            app.Act("sleep");
            Expect(!app.State.Sleeping, "Pet stays awake during focus");
            app.ToggleFocusPause();
            var reopened = new Companion(profile);
            Expect(reopened.FocusStatus == "paused" && reopened.State.PausedSeconds > 0 && reopened.State.PausedSeconds <= 1500, "Pause stores remaining seconds across restart");
            reopened.ToggleFocusPause();
            Expect(reopened.FocusStatus == "running" && reopened.State.FocusEndUtc > DateTime.UtcNow.Ticks, "Resume restores future deadline");
            reopened.State.FocusEndUtc = DateTime.UtcNow.AddMinutes(-1).Ticks;
            reopened.State.Quiet = true; reopened.Save();
            var overdue = new Companion(profile);
            overdue.Tick(); overdue.Tick();
            var finished = new Companion(profile);
            Expect(finished.FocusStatus == "idle" && finished.State.FocusCount == 1 && finished.State.FocusMinutes == 25, "Restart credits an overdue focus session exactly once in quiet mode");
            finished.StartFocus(7); finished.StopFocus();
            Expect(finished.State.FocusMinutes == 25 && finished.FocusStatus == "idle", "Cancelled focus gives no completion credit");
            finished.SetReminder(20);
            finished.State.ReminderUtc = DateTime.UtcNow.AddSeconds(-3).Ticks;
            finished.Tick();
            Expect(finished.State.ReminderUtc > DateTime.UtcNow.AddMinutes(19).Ticks, "Reminder advances to next deadline in quiet mode");
            finished.SetReminder(0);
            long disabledDeadline = finished.State.ReminderUtc;
            finished.Tick();
            Expect(finished.State.ReminderMinutes == 0 && finished.State.ReminderUtc == disabledDeadline, "Disabled reminder stays inactive");

            var state = finished.State;
            state.Fullness = 98; finished.Act("feed");
            Expect(state.Fullness == 100, "Food meter caps at full");
            state.Sleeping = true; state.Energy = 20; state.CareUtc = DateTime.UtcNow.AddHours(-20).Ticks;
            long now = DateTime.UtcNow.Ticks;
            Expect(state.UpdateCare(now) && state.Fullness == 97 && state.Energy == 44 && !state.UpdateCare(now), "Long absence applies capped sleep recovery only once");
            finished.FinishGame(9); finished.FinishGame(2);
            Expect(new Companion(profile).State.HighScore == 9, "Game high score persists");
            app.StopFocus();
        }

        private static void ChatFixtures(Companion app)
        {
            string cloud = "{\"output\":[{\"type\":\"reasoning\"},{\"content\":[{\"type\":\"output_text\",\"text\":\"hello\"},{\"type\":\"output_text\",\"text\":\"world\"}]}]}";
            Expect(app.ParseMessage(cloud, true) == "hello\nworld", "OpenAI Responses fixture with multiple text blocks");
            Expect(app.ParseMessage("{\"output\":[{\"content\":[{\"type\":\"refusal\",\"refusal\":\"declined\"}]}]}", true) == "declined", "OpenAI refusal fixture");
            Expect(app.ParseMessage("{\"message\":{\"role\":\"assistant\",\"content\":\"你好\"},\"done\":true}", false) == "你好", "Ollama chat fixture");
            Expect(app.ParseMessage("{\"output\":[]}", true) == "" && app.ParseMessage("{}", false) == "", "Empty provider payloads");
            Expect(app.ReplyAsync(" ").GetAwaiter().GetResult().Length > 0 &&
                app.ReplyAsync(new string('A', 6001)).GetAwaiter().GetResult().Contains("6000"), "Input size checks");
        }

        private static byte[] Pixels(BitmapSource original)
        {
            BitmapSource image = original.Format == PixelFormats.Bgra32 || original.Format == PixelFormats.Pbgra32 ? original :
                new FormatConvertedBitmap(original, PixelFormats.Bgra32, null, 0);
            int stride = checked(image.PixelWidth * 4);
            var data = new byte[checked(stride * image.PixelHeight)];
            image.CopyPixels(data, stride, 0);
            return data;
        }

        private static string Digest(byte[] data)
        {
            using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(data));
        }

        private static void EmbeddedArtwork(Companion app)
        {
            var poses = new HashSet<string>();
            var keys = new List<string> { "idle", "happy", "think", "shy", "sleep", "focus", "snack", "wave" };
            keys.AddRange(DragonVoice.GestureKeys);
            for (int i = 0; i < 8; i++) keys.Add("walk-" + i);
            foreach (string key in keys)
            {
                BitmapSource sprite = app.Art(key);
                byte[] data = Pixels(sprite);
                int opaque = 0, clear = 0;
                for (int i = 3; i < data.Length; i += 4)
                    if (data[i] == 0) clear++; else if (data[i] >= 240) opaque++;
                Expect(sprite.PixelWidth >= 150 && sprite.PixelHeight >= 150 && opaque > 3000 && clear > 3000 &&
                    poses.Add(Digest(data)), "Unique transparent sprite / " + key);
            }
            bool groupIcon = false;
            EnumResourceNames(GetModuleHandle(null), new IntPtr(14), delegate {
                groupIcon = true; return false;
            }, IntPtr.Zero);
            Expect(groupIcon, "Executable includes native icon group");
        }

        private static void Windows(Companion app, string snapshots)
        {
            if (!string.IsNullOrEmpty(snapshots)) Directory.CreateDirectory(snapshots);
            app.State.Scale = 1; app.State.ReducedMotion = true; app.State.Quiet = false;
            var pet = new PetWindow(app);
            IntPtr handle = new WindowInteropHelper(pet).EnsureHandle();
            try
            {
                Expect(pet.AllowsTransparency && !pet.ShowInTaskbar, "Transparent taskbar-free WPF window");
                app.State.PassThrough = true; app.State.Scale = 1.5; pet.ApplySettings();
                Expect((GetWindowLong(handle, -20) & 0x20) != 0 && pet.Width > 300, "Native click-through and live scale change");
                app.State.PassThrough = false; app.State.Scale = 1; pet.ApplySettings();
                Expect((GetWindowLong(handle, -20) & 0x20) == 0, "Native click-through can be reversed");
                pet.SetBasePose("sleep"); pet.Say("午安。", "shy");
                var bubble = FindChild<TextBlock>((DependencyObject)pet.Content, b => b.Text == "午安。");
                Expect(bubble != null && ((Border)bubble.Parent).Visibility == Visibility.Visible, "Speech appears on interaction");
                app.State.Quiet = true; pet.ApplySettings(); pet.Say("静音", "happy");
                Expect(((Border)bubble.Parent).Visibility == Visibility.Collapsed, "Quiet mode suppresses speech bubble");
                app.State.Quiet = false; pet.ApplySettings(); pet.Say("我在这里。", "idle");
                Snapshot(pet, "pet", snapshots);
                pet.SayJournalReminder("手帐里夹了一张书签。");
                Expect(((Border)bubble.Parent).IsHitTestVisible, "Gentle journal bubble is a shortcut to the notebook");
                pet.Say("休息一会儿。","idle");
                Expect(!((Border)bubble.Parent).IsHitTestVisible, "Normal speech restores the transparent hit area");
            }
            finally { pet.Close(); }

            var studio = new StudioWindow(app);
            try
            {
                var pageImages = new HashSet<string>();
                foreach (string page in new[] { "home", "gallery", "echoes", "games", "music", "stickers", "travel", "weather", "planner", "focus", "journal", "settings" })
                {
                    studio.ShowPage(page); studio.Refresh();
                    Expect(pageImages.Add(Snapshot(studio, page, snapshots)), "Distinct rendered studio page / " + page);
                }
                CheckGestureGallery(studio, app);
                ContextGestures(studio,app,snapshots);
                CheckActionScenes(studio,app,snapshots);
                CheckCareMeters(studio, app, snapshots);
                CheckMusicWindow(studio, app);
                CheckJournalControls(studio, app);
                PlannerChecks.Window(studio, app, Expect);
                CheckTravelWindow(studio, app, snapshots);
                WeatherWindowChecks(studio, app, snapshots);
                CheckStoryWindow(studio, snapshots);
            }
            finally { studio.Close(); }

            CheckStarRound(app,snapshots);
        }

        private static void CheckStarRound(Companion app,string snapshots)
        {
            var game = new StarGame(app);
            try
            {
                var board = (FrameworkElement)game.Content;
                var start = FindChild<Button>(board, b => Equals(b.Content, "开始摘星"));
                Expect(start != null, "Game offers a start action");
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var star = FindChild<Button>(board, b => AutomationProperties.GetName(b).Contains("已点亮"));
                Expect(star != null, "Starting game lights a target");
                Snapshot(game, "game", snapshots);
                star.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(FindChild<TextBlock>(board, t => t.Text.StartsWith("接住了")) != null, "Clicking the lit star awards points");
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(Equals(start.Content, "继续摘星"), "Game pauses");
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(Equals(start.Content, "暂停"), "Game resumes");
            }
            finally { game.Close(); }
        }

        private static void CheckGestureGallery(StudioWindow studio, Companion app)
        {
            studio.ShowPage("gallery");
            var illustrations = new Dictionary<string, string> {
                { "提灯寻路", "lantern" }, { "镜中寻星", "telescope" }, { "拉小提琴", "violin" }, { "低头闻花", "flower" },
                { "折一只鹤", "origami" }, { "撑开雨伞", "rain" }, { "烘星饼干", "bake" }, { "展信细读", "letter" },
                { "沿途写生", "sketch" }, { "递上围巾", "scarf" }, { "轻摇铜铃", "bell" }, { "展开地图", "map" },
                { "给花浇水", "water" }, { "草地野餐", "picnic" }
            };
            var root = (FrameworkElement)studio.Content;
            foreach (var pose in illustrations) {
                var tile = FindChild<Button>(root, b => AutomationProperties.GetName(b) == pose.Key);
                tile.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var hero = FindChild<Image>(root, i => i.Width == 180 && i.Source == app.Art(pose.Value));
                Expect(hero != null && FindChild<Button>(root, b => Equals(b.Content, "再做一次")) != null,
                    "Gallery selects and offers to repeat the illustrated gesture / " + pose.Value);
            }
        }

        private static void CheckCareMeters(StudioWindow studio, Companion app, string snapshots)
        {
            studio.ShowPage("home");
            var root = (FrameworkElement)studio.Content;
            var text = FindChild<TextBlock>(root, b => AutomationProperties.GetName(b) == "属性回应");
            int bond = app.State.Bond, energy = app.State.Energy, food = app.State.Fullness;
            foreach (string label in new[] { "亲密度", "精力", "饱腹感" }) {
                var button = FindChild<Button>(root, b => AutomationProperties.GetName(b) == "问问" + label);
                string old = text.Text;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(text.Text.Length > 4 && text.Text != old, "Clickable care meter answers in the home panel / " + label);
            }
            Expect(app.State.Bond == bond && app.State.Energy == energy && app.State.Fullness == food,
                "Looking at a meter leaves all three values unchanged");
            Snapshot(studio, "care-meter", snapshots);
            bool sleeping = app.State.Sleeping;
            if (app.FocusStatus == "idle") {
                app.State.Sleeping = true;
                string pose;
                app.AskCareMeter("精力",out pose);
                Expect(pose == "sleep" && app.State.Sleeping, "Checking energy during a nap keeps the sleeping pose");
                app.State.Sleeping = sleeping;
            }
        }

        private static void VerifyCareReactions(DragonVoice voice)
        {
            var states = new[] {
                new[] { 25, 25, 25 }, new[] { 50, 50, 10 }, new[] { 50, 10, 50 },
                new[] { 50, 90, 90 }, new[] { 50, 50, 90 }, new[] { 50, 90, 50 },
                new[] { 10, 50, 50 }, new[] { 50, 50, 50 }, new[] { 90, 50, 50 }
            };
            var groups = new HashSet<CareMood>();
            foreach (int[] s in states) {
                var state = new PetState { Bond = s[0], Energy = s[1], Fullness = s[2] };
                var mood = CareMood.From(state);
                groups.Add(mood);
                string first = voice.IdlePose(state,null), next = voice.IdlePose(state,first);
                Expect(first != next && voice.IsGesture(first) && voice.IsGesture(next) &&
                    voice.StateGreeting(state,8).StartsWith("早安。") && voice.Pat(state).Length > 4 &&
                    voice.Snack(state).Length > 4 && voice.Ambient(state).Length > 4,
                    "Care state has playable body language, greeting, affection, ambient and meal replies / " + mood.Caption);
            }
            Expect(groups.Count == states.Length, "Bond, energy and fullness produce nine distinct friendly response groups");
            string[] asks = { "请画风景吧", "递一条围巾", "摇一下铃", "展开地图", "给风铃花浇水", "一起去野餐" };
            foreach (var ask in asks) Expect(voice.IsGesture(DragonVoice.RequestedGesture(ask)), "New gesture can be asked for offline / " + ask);
        }

        private static void TravelPersistence(string profile)
        {
            var traveler = new Companion(profile);
            int count = 0;
            var postmarks = new HashSet<string>();
            foreach (TravelRoute route in TravelRoute.All)
                foreach (Postcard card in route.Cards) {
                    traveler.CollectPostcard(card); traveler.CollectPostcard(card);
                    postmarks.Add(Digest(Pixels(traveler.Art("postmark-" + card.Key))));
                    count++;
                }
            var saved = new Companion(profile);
            Expect(postmarks.Count == count, "Every travel branch has its own illustrated souvenir stamp");
            Expect(TravelRoute.All.Length == 16 && count == 48 && saved.State.Postcards.Count == count,
                "Sixteen destinations and all 48 postcards are collectible, idempotent and restored from disk");
            saved.State.Postcards.Add("not-a-card"); saved.State.Postcards.Add(saved.State.Postcards[0]);
            saved.State.Normalize();
            Expect(saved.State.Postcards.Count == count, "Postcard album ignores unknown and duplicate keys");
            var previousEdition = new List<string> { "saturn", "lamplight", "bluebell", "puddle", "papercrane", "envelope" };
            var old = new PetState { Postcards = previousEdition };
            old.Normalize();
            Expect(old.Postcards.Count == 6 && old.Postcards.TrueForAll(TravelRoute.HasPostcard),
                "All six legacy postcard identifiers remain readable");
            foreach (TravelTrail trail in TravelTrail.All) {
                var itinerary = new List<string>();
                foreach (string key in trail.Stops) {
                    Expect(trail.Next(itinerary) == key && TravelRoute.Find(key) != null, "Travel clue is reachable / " + key);
                    itinerary.Add(key);
                }
                Expect(trail.Next(itinerary) == null && !string.IsNullOrWhiteSpace(trail.Keepsake),
                    "Completed itinerary reveals its personal afterword / " + trail.Name);
            }
        }

        private static void CheckTravelWindow(StudioWindow studio, Companion app, string snapshots)
        {
            studio.ShowPage("travel");
            var root = (FrameworkElement)studio.Content;
            Expect(FindChild<TextBlock>(root, b => b.Text == "龙娘") != null &&
                studio.Title.Contains("龙娘"), "Sidebar uses 龙娘 and the window keeps its Chinese title");
            var garden = FindChild<Button>(root, b => Equals(b.Content, "风铃花园"));
            garden.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var option = FindChild<Button>(root, b => Equals(b.Content, "绕去桥边听雨"));
            option.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(app.State.Postcards.Contains("puddle") &&
                FindChild<TextBlock>(root, b => b.Text == "已收入收藏") != null, "Travel choice opens and saves its illustrated postcard");
            Snapshot(studio, "postcard", snapshots);
            Expect(FindChild<Button>(root,b=>Equals(b.Content,"放大明信片"))!=null && FindChild<Button>(root,b=>Equals(b.Content,"云帆渡口"))!=null,
                "Travel page exposes the new destination and reopening a collected postcard");
            var route=TravelRoute.All[0];
            var viewer=studio.CreatePostcard(route,route.Cards[0]);
            try {
                var front=Snapshot(viewer,"postcard-large",snapshots);
                var flip=FindChild<Button>((FrameworkElement)viewer.Content,b=>AutomationProperties.GetName(b)=="翻面读信");
                flip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(Equals(flip.Content,"翻看风景") && front!=Snapshot(viewer,"postcard-letter",snapshots),"Large postcard flips from painted landscape to its own letter");
            } finally {viewer.Close();}
            var other = FindChild<Button>(root, b => Equals(b.Content, "月光邮局"));
            other.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            FindChild<Button>(root, b => Equals(b.Content, "全部收藏")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var card = FindChild<Button>(root, b => AutomationProperties.GetName(b) == "桥上有两片天空");
            card.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(FindChild<TextBlock>(root, b => b.Text.Contains("半分钟")) != null, "Album reopens an earlier ending across destinations");
            FindChild<Button>(root, b => Equals(b.Content, "银杏小站")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            FindChild<Button>(root, b => Equals(b.Content, "替站长摇一次铃")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(app.State.Postcards.Contains("platformbell"), "New destination records its own ending");
            FindChild<Button>(root, b => Equals(b.Content, "联程 · 琉璃夜市")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            FindChild<Button>(root, b => Equals(b.Content, "选一颗玻璃铃")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            FindChild<Button>(root, b => Equals(b.Content, "联程 · 雪松汤屋")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            FindChild<Button>(root, b => Equals(b.Content, "在廊下分一壶热茶")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(FindChild<TextBlock>(root, b => b.Text == "联程寄语") != null,
                "Three distinct destinations deliver a complete itinerary afterword through normal UI");
            CheckNewTravelBranches(studio,app,snapshots,false);
        }

        private static void CheckNewTravelBranches(StudioWindow studio, Companion app, string snapshots, bool live)
        {
            var root=(FrameworkElement)studio.Content;
            foreach(string destination in new[]{"杏雨修伞铺","盐田镜湖","旧钟塔报时房","石榴染坊","极光雪驿"}) {
                var place=Array.Find(TravelRoute.All,r=>r.Name==destination);
                foreach(var ending in place.Cards) {
                    FindChild<Button>(root,b=>Equals(b.Content,place.Name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    FindChild<Button>(root,b=>Equals(b.Content,ending.Choice)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(!app.State.Postcards.Contains(ending.Key) || FindChild<TextBlock>(root,t=>t.Text==ending.Message)==null)
                        throw new InvalidOperationException("Incorrect postcard branch / "+ending.Key);
                    var viewer=live && studio.OwnedWindows.Count==1 ? studio.OwnedWindows[0] :
                        !live ? studio.CreatePostcard(place,ending) : null;
                    if(viewer==null || !viewer.Title.StartsWith(ending.Title)) throw new InvalidOperationException("Postcard failed to open / "+ending.Key);
                    try {
                        var card=(FrameworkElement)viewer.Content;
                        if(FindChild<Image>(card,i=>i.Source==app.Art(place.Scene))==null ||
                           FindChild<Image>(card,i=>i.Source==app.Art("postmark-"+ending.Key))==null)
                            throw new InvalidOperationException("Card art did not match its destination / "+ending.Key);
                        if(ending.Key=="auroravial") Snapshot(viewer,"极光雪驿-明信片",snapshots);
                        var flip=FindChild<Button>(card,b=>AutomationProperties.GetName(b)=="翻面读信");
                        flip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        var size=new Size(viewer.Width,viewer.Height);
                        card.Measure(size);card.Arrange(new Rect(size));card.UpdateLayout();
                        var letter=FindChild<TextBlock>(card,t=>t.Text==ending.Message);
                        if(!Equals(flip.Content,"翻看风景") || letter==null || (live && !letter.IsVisible))
                            throw new InvalidOperationException("Card back did not match its branch / "+ending.Key);
                        if(ending.Key=="auroravial") Snapshot(viewer,"极光雪驿-来信",snapshots);
                    } finally {viewer.Close();}
                }
                Expect(true,"Three choices lead to matching collectible illustrations and letters / "+place.Name);
            }
        }

        private static void CheckStoryWindow(StudioWindow studio, string snapshots)
        {
            var reader = studio.CreateStoryReader();
            try {
                var root = (FrameworkElement)reader.Content;
                var story = Array.Find(FiresideStory.Shelf, item => FindChild<TextBlock>(root, t => t.Text == item.Title) != null);
                Expect(story != null, "Story reader opens a story with two authored choices");
                Snapshot(reader, "storybook", snapshots);
                var branch = story.Paths[1];
                FindChild<Button>(root, b => Equals(b.Content, branch.Label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(FindChild<TextBlock>(root, t => t.Text == branch.Ending) != null, "Reader displays chosen branch");
                FindChild<Button>(root, b => Equals(b.Content, "后来呢？")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(FindChild<TextBlock>(root, t => t.Text == branch.Postscript) != null, "Reader continues to that branch's own postscript");
                FindChild<Button>(root, b => Equals(b.Content, "听另一条路")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(FindChild<Button>(root, b => Equals(b.Content, story.Paths[0].Label)) != null, "Reader can reopen both branches");
            } finally { reader.Close(); }
        }

        private static T FindChild<T>(DependencyObject node, Predicate<T> predicate) where T : DependencyObject
        {
            T item = node as T;
            if (item != null && predicate(item)) return item;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                T found = FindChild<T>(VisualTreeHelper.GetChild(node, i), predicate);
                if (found != null) return found;
            }
            return null;
        }

        private static string Snapshot(Window window, string label, string path)
        {
            var page = (FrameworkElement)window.Content;
            window.Content = null;
            try
            {
                var size = new Size(window.Width, window.Height);
                page.Measure(size); page.Arrange(new Rect(size)); page.UpdateLayout();
                var target = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
                if(!window.AllowsTransparency && window.Background!=null) {
                    var background=new DrawingVisual();
                    using(var dc=background.RenderOpen()) dc.DrawRectangle(window.Background,null,new Rect(size));
                    target.Render(background);
                }
                target.Render(page);
                byte[] data = Pixels(target);
                int visible = 0;
                for (int i = 3; i < data.Length; i += 4) if (data[i] > 127) visible++;
                Expect(visible > 2000, "Offscreen render contains visible content / " + label);
                if (!string.IsNullOrEmpty(path))
                {
                    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(target));
                    using (var file = File.Create(Path.Combine(path, label + ".png"))) encoder.Save(file);
                }
                return Digest(data);
            }
            finally { window.Content = page; }
        }

        private delegate bool ResourceName(IntPtr module, IntPtr type, IntPtr name, IntPtr parameter);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumResourceNames(IntPtr module, IntPtr type, ResourceName callback, IntPtr parameter);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetWindowLong(IntPtr hwnd, int index);
    }
}
