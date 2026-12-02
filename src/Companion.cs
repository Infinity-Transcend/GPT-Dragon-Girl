using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace Lunaria
{
    public sealed partial class Companion
    {
        readonly StateStore store;
        readonly Random rng = new Random();
        readonly DragonVoice voice;
        readonly Dictionary<string, BitmapSource> images = new Dictionary<string, BitmapSource>();
        // The gallery follows the frame actually displayed by the desktop window.
        internal event Action<BitmapSource, double, double, bool> WalkFrameShown;
        internal Stroll WalkingStyle {get {return pet!=null ? pet.WalkingStyle : null;}}
        internal void WarmWalk()
        {
            if (pet != null) pet.WarmWalk();
        }
        internal void ShowWalkFrame(BitmapSource image, double phase, double cycles, bool toRight)
        {
            var show = WalkFrameShown;
            if (show != null) show(image, phase, cycles, toRight);
        }
        PetWindow pet;
        StudioWindow studio;
        StarGame game;
        Forms.NotifyIcon tray;
        DispatcherTimer ticker;
        bool quitting, storeError;
        readonly DateTime startedUtc = DateTime.UtcNow;
        DateTime nextAmbient = DateTime.UtcNow.AddMinutes(9);
        public bool StartsWithWindows { get; private set; }
        public PetState State { get; private set; }
        public string FocusStatus { get { return State.FocusEndUtc > 0 ? "running" : State.PausedSeconds > 0 ? "paused" : "idle"; } }
        int SecondsLeft { get { return State.FocusEndUtc > 0 ? (int)Math.Max(0, Math.Min(10800, Math.Ceiling((State.FocusEndUtc - DateTime.UtcNow.Ticks) / (double)TimeSpan.TicksPerSecond))) : State.PausedSeconds; } }
        public string FocusClock { get { int sec = SecondsLeft; return string.Format("{0:00}:{1:00}", sec / 60, sec % 60); } }

        internal Companion(string directory)
        {
            browserProfileRoot = directory;
            store = new StateStore(directory);
            State = store.Load();
            voice = new DragonVoice(rng,State.RecentWeatherGestures,State);
        }

        public BitmapSource Art(string key)
        {
            if(key=="drag-brace")key="drag-brace-neutral";
            BitmapSource cached;
            if (State.MatureForm) key=FormArt.Resolve(key);
            if (images.TryGetValue(key, out cached)) return cached;
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("art." + key + ".png"))
            {
                if (input == null) throw new FileNotFoundException("程序缺少角色立绘 " + key);
                var bitmap = new BitmapImage();
                bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = input; bitmap.EndInit(); bitmap.Freeze();
                images.Add(key, bitmap); return bitmap;
            }
        }

        internal void Start()
        {
            try {
                using (var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    StartsWithWindows = run != null && string.Equals(run.GetValue(PublicProfile.ProductId) as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
            }
            catch (System.Security.SecurityException) { StartsWithWindows = false; }
            catch (UnauthorizedAccessException) { StartsWithWindows = false; }
            catch (IOException) { StartsWithWindows = false; }
            pet = new PetWindow(this);
            tray = new Forms.NotifyIcon();
            tray.Text = PetName + " · 桌面伙伴";
            tray.Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            var menu = new Forms.ContextMenuStrip();
            menu.Font = new Font("Microsoft YaHei UI", 9);
            var openHouse = Add(menu, "打开陪伴手帐", OpenHouse);
            var form = Add(menu, SwitchFormLabel, () => SetForm(!MatureForm));
            menu.Opening += delegate { form.Text = SwitchFormLabel; };
            Add(menu, "专注计时", () => OpenPanel("focus"));
            Add(menu, "待办与便笺", () => OpenPanel("journal"));
            Add(menu, "聊天表情册", () => OpenPanel("stickers"));
            Add(menu, "日历与闹钟", () => OpenPanel("planner"));
            Add(menu, "窗边天气", () => OpenPanel("weather"));
            Add(menu, "游戏室", () => OpenPanel("games"));
            Add(menu, "唱片室", () => OpenPanel("music"));
            var summonEcho = Add(menu, "召唤分身", () => AddEcho());
            Add(menu, "分身小庭", () => OpenPanel("echoes"));
            menu.Opening += delegate {
                openHouse.Text = studio != null && studio.TrayPage != null ? "还原陪伴小屋" : "打开陪伴手帐";
                summonEcho.Enabled = EchoCount < MaxEchoes;
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            var hidden = Add(menu, "", () => { if (pet.IsVisible) pet.Hide(); else pet.Show(); });
            var pass = Add(menu, "鼠标穿透", TogglePassThrough);
            var quiet = Add(menu, "安静模式", () => { State.Quiet = !State.Quiet; ApplySettings(); });
            var reminders = new Forms.ToolStripMenuItem("休息提醒");
            foreach (int minutes in new[] { 0, 20, 45, 60 })
            {
                int selected = minutes;
                var option = new Forms.ToolStripMenuItem(minutes == 0 ? "关闭" : "每 " + minutes + " 分钟");
                option.Click += delegate { SetReminder(selected); };
                reminders.DropDownItems.Add(option);
                menu.Opening += delegate { option.Checked = State.ReminderMinutes == selected; };
            }
            menu.Items.Add(reminders);
            Add(menu, "找回桌宠位置", ResetPosition);
            Add(menu, "桌面设置", () => OpenPanel("settings"));
            menu.Items.Add(new Forms.ToolStripSeparator());
            Add(menu, "退出桌宠", Quit);
            menu.Opening += delegate { hidden.Text = pet.IsVisible ? "暂时隐藏桌宠" : "显示桌宠"; pass.Checked = State.PassThrough; quiet.Checked = State.Quiet; };
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { OpenHouse(); };
            tray.Visible = true;
            pet.Show(); pet.ApplySettings(); RestoreEchoes(); UpdatePose();
            if (State.ProactiveHello && !State.Quiet && !State.Sleeping && FocusStatus == "idle" &&
                (!State.DeskAwareness || DesktopAcceptsAwareness())) GreetAtDesk(false);
            ticker = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            ticker.Tick += delegate { Tick(); };
            ticker.Start();
            Application.Current.SessionEnding += delegate { Save(); };
        }

        static Forms.ToolStripMenuItem Add(Forms.ContextMenuStrip menu, string label, Action click)
        {
            var item = new Forms.ToolStripMenuItem(label);
            item.Click += delegate { click(); };
            menu.Items.Add(item); return item;
        }

        internal void Tick()
        {
            TickPlanner();
            if (pet != null && AutoUpdateDue(DateTime.UtcNow)) BeginReleaseCheck();
            if (pet != null) PollSharedChat();
            if (pet != null) PollChatGpt();
            long now = DateTime.UtcNow.Ticks;
            if (State.FocusEndUtc > 0 && now >= State.FocusEndUtc)
            {
                int minutes = State.FocusLength;
                ClearFocus(); State.FocusCount++; State.FocusMinutes += minutes; State.Bond = PetState.Meter(State.Bond + 3);
                Save(); UpdatePose();
                Notify("专注完成", string.Format(voice.Line("focusDone"),minutes), "cheer");
            }
            if (State.ReminderMinutes > 0 && now >= State.ReminderUtc)
            {
                State.ReminderUtc = DateTime.UtcNow.AddMinutes(State.ReminderMinutes).Ticks; Save();
                if (FocusStatus == "idle" && !State.Sleeping) Notify("休息片刻", voice.Line("rest"), "stretch");
            }
            if (!TickJournalReminder()) TickDeskAwareness();
            if (State.UpdateCare(now)) Save();
            if (studio != null && studio.IsVisible) studio.Refresh();
        }

        void Notify(string title, string message, string pose)
        {
            if (State.Quiet) return;
            if (pet != null) pet.Say(message, pose);
            if (tray != null) tray.ShowBalloonTip(4500, title, message, Forms.ToolTipIcon.Info);
        }
        void UpdatePose()
        {
            if (pet != null) pet.SetBasePose(FocusStatus != "idle" ? "focus" : State.Sleeping ? "sleep" : "idle");
            UpdateEchoPoses();
        }
        internal void OpenHouse()
        {
            OpenPanel(studio == null ? "home" : studio.TrayPage ?? "home");
        }
        public void OpenPanel(string page)
        {
            nextSync = DateTime.MinValue;
            if (studio == null)
            {
                studio = new StudioWindow(this);
                studio.Closing += (s,e) => { if (!quitting) { e.Cancel = true; studio.Hide(); Save(); } };
            }
            studio.ShowPage(page); studio.Show();
            if (studio.WindowState == WindowState.Minimized) studio.WindowState = WindowState.Normal;
            studio.Activate();
        }
        public void Save()
        {
            try { store.Save(State); storeError = false; }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw;
                if (!storeError && tray != null) tray.ShowBalloonTip(4000, "存档暂时不可写", "请检查本地用户文件夹的空间与写入权限。", Forms.ToolTipIcon.Warning);
                storeError = true;
            }
        }
        public void ApplySettings()
        {
            if (pet != null) pet.ApplySettings();
            ApplyEchoSettings();
            ApplyDeskAwarenessSetting();
            Save();
            if (studio != null && studio.IsVisible) studio.Refresh();
        }
        public void TogglePassThrough() { State.PassThrough = !State.PassThrough; ApplySettings(); }
        static string StartupCommand { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\""; } }
        public void ToggleWindowsStartup()
        {
            try
            {
                using (var run = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (StartsWithWindows) run.DeleteValue(PublicProfile.ProductId, false);
                    else run.SetValue(PublicProfile.ProductId, StartupCommand);
                    StartsWithWindows = !StartsWithWindows;
                }
            }
            catch (Exception ex)
            {
                if (!(ex is System.Security.SecurityException) && !(ex is UnauthorizedAccessException) && !(ex is IOException)) throw;
                MessageBox.Show("当前账户无法更改登录启动设置。", PetName);
            }
        }
        public void ResetPosition() { if (pet != null) { pet.Show(); pet.ResetPosition(); } }
        public void Quit()
        {
            InterruptScene();
            if (quitting) return;
            quitting = true;
            if (music != null) music.Dispose();
            CloseGameAudio();
            if (sharedReader != null) sharedReader.Dispose();
            if (chatGptBrowser != null) chatGptBrowser.Dispose();
            if (ticker != null) ticker.Stop();
            CloseEchoes();
            Save();
            if (tray != null) { tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Icon.Dispose(); tray.Dispose(); }
            Application.Current.Shutdown();
        }
        public void StartFocus(int minutes)
        {
            if (FocusStatus != "idle") return;
            State.FocusLength = Math.Max(1, Math.Min(180, minutes));
            State.FocusEndUtc = DateTime.UtcNow.AddMinutes(State.FocusLength).Ticks;
            State.Sleeping = false; Save(); UpdatePose();
            if (pet != null) pet.Say(string.Format(voice.Line("focusStart"), State.FocusLength), "focus");
        }
        public void ToggleFocusPause()
        {
            if (FocusStatus == "running")
            {
                if (SecondsLeft <= 0) { Tick(); return; }
                State.PausedSeconds = SecondsLeft; State.FocusEndUtc = 0;
            }
            else if (FocusStatus == "paused")
            {
                State.FocusEndUtc = DateTime.UtcNow.AddSeconds(State.PausedSeconds).Ticks; State.PausedSeconds = 0;
            }
            Save();
        }
        void ClearFocus() { State.FocusLength = 0; State.FocusEndUtc = 0; State.PausedSeconds = 0; }
        public void StopFocus() { ClearFocus(); Save(); UpdatePose(); }
        public void SetReminder(int minutes)
        {
            State.ReminderMinutes = Math.Max(0, Math.Min(240, minutes));
            State.ReminderUtc = DateTime.UtcNow.AddMinutes(State.ReminderMinutes).Ticks; Save();
        }
        public void AddTask(string text)
        {
            text = (text ?? "").Trim(); if (text.Length == 0) return;
            int id = State.Tasks.Count == 0 ? 1 : State.Tasks.Max(t => t.Id) + 1;
            State.Tasks.Add(new PetTask { Id = id, Text = text.Substring(0, Math.Min(300,text.Length)), AddedUtc = DateTime.UtcNow.Ticks }); Save();
        }
        public void ToggleTask(int id)
        {
            var task = State.Tasks.Find(t => t.Id == id);
            if (task != null) { task.Done = !task.Done; Save(); }
        }
        public void RemoveTask(int id) { State.Tasks.RemoveAll(t => t.Id == id); Save(); }

        public string PerformGesture(string key)
        {
            if (!voice.IsGesture(key)) return "";
            string line = key == "wave" ? voice.StateGreeting(State,DateTime.Now.Hour) : voice.Line(key);
            if (pet != null) pet.Say(line,key);
            return line;
        }
        public void Act(string key)
        {
            if(key=="pet"){HeadPat(1);return;}
            touchPreviewEnd=0;
            if (key.StartsWith("scene-",StringComparison.Ordinal)) { PlayScene(ActionScene.Find(key.Substring(6))); return; }
            InterruptScene();
            var stroll=Stroll.Find(key);
            if(stroll!=null) {if(pet!=null) pet.WalkNow(stroll);return;}
            if (key.StartsWith("gesture-",StringComparison.Ordinal))
            {
                PerformGesture(key.Substring(8));
                return;
            }
            string pose, message;
            switch (key)
            {
                case "walk": if (pet != null) pet.WalkNow(); return;
                case "fly": if (pet != null) pet.FlyNow(); return;
                case "fly-bank": if (pet != null) pet.FlyNow(FlightStyle.Bank); return;
                case "focus": OpenPanel("focus"); return;
                case "play":
                    if (game != null) { game.Activate(); return; }
                    game = new StarGame(this); game.Closed += delegate { game = null; }; game.Show(); return;
                case "sleep":
                    if (FocusStatus != "idle") { if (pet != null) pet.Say("书里还夹着这轮计时呢，等结束了我再睡。","think"); return; }
                    State.Sleeping = true; pose = "sleep"; message = voice.Line("nap"); break;
                case "wake": State.Sleeping = false; pose = "wave"; message = voice.Line("wake"); break;
                case "feed": State.Sleeping = false;
                    message = voice.Snack(State);
                    pose = State.Fullness >= 95 ? "picnic" : CareMood.From(State).MealPose;
                    State.Fullness = PetState.Meter(State.Fullness + 12); break;
                default: return;
            }
            State.Bond = PetState.Meter(State.Bond + 1);
            Save(); UpdatePose(); if (pet != null) pet.Say(message, pose);
            if (studio != null && studio.IsVisible) studio.Refresh();
        }

        internal void FinishGame(int score)
        {
            State.HighScore = Math.Max(State.HighScore,score);
            State.Energy = PetState.Meter(State.Energy - Math.Min(4, score));
            State.Bond = PetState.Meter(State.Bond + Math.Min(4,score)); Save();
            if (pet != null) pet.Say(score == 0 ? "那颗星跑得真快。下次等它一亮，我们就伸手。" : string.Format(voice.Line("win"),score),"cheer");
        }
        string Command(string text)
        {
            if (IsWeatherQuestion(text)) return TellWeather();
            var match = Regex.Match(text, @"^(?:开始)?专注\s*(\d{1,3})\s*(?:分钟)?[吧！!。]?$");
            if (match.Success)
            {
                int minutes = int.Parse(match.Groups[1].Value);
                if (minutes < 1 || minutes > 180) return "一次专注可以设为 1 到 180 分钟。";
                if (FocusStatus != "idle") return "已有一段专注计时，剩余 " + FocusClock + "。";
                StartFocus(minutes); return "计时开始了。接下来 " + minutes + " 分钟，我在旁边读书。";
            }
            match = Regex.Match(text, @"^(?:待办|记一件事)[ \t：:]+(.+)$");
            if (match.Success) { AddTask(match.Groups[1].Value); return "写进待办了。完成后可以去手帐里打个勾。"; }
            if (text == "几点了" || text == "现在几点") return "现在是 " + DateTime.Now.ToString("HH:mm") + "。";
            if (text == "待办" || text == "我的待办")
            {
                var pending = State.Tasks.Where(t => !t.Done).ToList();
                return pending.Count == 0 ? "手帐里没有待完成的事。" : "还有 " + pending.Count + " 件事。\n" + string.Join("\n", pending.Take(8).Select(t => "· " + t.Text));
            }
            return null;
        }
        public string Reply(string text)
        {
            text = (text ?? "").Trim();
            string scene = PlayRequestedScene(text);
            if (scene != null) return scene;
            var result = Command(text);
            if (result != null) { voice.CloseStory(); return result; }
            string gesture = DragonVoice.RequestedGesture(text);
            if (gesture != null) { voice.CloseStory(); return PerformGesture(gesture); }
            string topic = text.TrimEnd('？','?','！','!','呀','呢','。');
            if (topic == "你现在想做什么" || topic == "你想做什么" || topic == "今天想做什么" || topic == "你想做点什么") {
                voice.CloseStory();
                var line = State.Sleeping || FocusStatus != "idle" ? CareCaption : voice.Ambient(State);
                if (pet != null) pet.Say(line,CarePose);
                return line;
            }
            return voice.OfflineReply(text, State, FocusStatus, FocusClock);
        }
    }
}
