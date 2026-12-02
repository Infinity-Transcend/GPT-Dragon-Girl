using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Lunaria
{
    public partial class StudioWindow : Window
    {
        private readonly Companion app;
        private readonly Grid body = new Grid();
        private readonly Dictionary<string, Button> nav = new Dictionary<string, Button>();
        private readonly Dictionary<string, ScrollViewer> pages = new Dictionary<string, ScrollViewer>();
        private readonly Dictionary<string, Action> updates = new Dictionary<string, Action>();
        private readonly TextBlock clock = Label("", 12, Muted);
        private readonly TextBlock day = Label("", 12, Muted);
        private readonly TextBlock heading = Label("", 26, Ink, true);
        private static readonly FontFamily FontUI = new FontFamily("Segoe UI, Microsoft YaHei UI");
        private const string Ink = "#30293D", Muted = "#736C80", Accent = "#7558A8", Line = "#E5DFEB", Soft = "#F4F0F8", Paper = "#F9F8FB";
        private string current;
        internal string TrayPage { get; private set; }
        private static readonly string[] PageKeys = { "home", "gallery", "echoes", "stickers", "games", "music", "travel", "weather", "planner", "focus", "journal", "settings" };
        private static readonly string[] PageNames = { "陪伴小屋", "动作图鉴", "分身小庭", "聊天表情册", "游戏室", "唱片室", "旅行手记", "窗边天气", "日历与闹钟", "专注时光", "随身手帐", "桌宠设置" };
        private static readonly string[] NavIcons = { "home", "gallery", "echoes", "sticker", "games", "music", "post", "sky", "calendar", "timer", "journal", "settings" };
        private readonly DispatcherTimer memoDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        private bool memoDirty;
        private Button nightShortcut;
        private Action syncNightSwitch;

        public StudioWindow(Companion app)
        {
            this.app = app;
            HouseTheme.ApplyWindow(this,app.State.NightMode);
            app.NameOn(this, TitleProperty, "{0} · 陪伴小屋");
            Width = Math.Min(960, SystemParameters.WorkArea.Width);
            Height = Math.Min(774, SystemParameters.WorkArea.Height);
            MinWidth = Math.Min(710, SystemParameters.WorkArea.Width);
            MinHeight = Math.Min(480, SystemParameters.WorkArea.Height);
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = FontUI;
            Background = HouseTheme.Brush(Paper,false,this);
            Foreground = HouseTheme.Brush(Ink,true,this);
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            UseLayoutRounding = true;
            WindowChrome.SetWindowChrome(this, new WindowChrome {
                CaptionHeight = 0, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(6), UseAeroCaptionButtons = false
            });
            var root = new Grid { Background = Brush(Paper) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            Content = root;
            root.Children.Add(TitleBar());
            var main = new Grid();
            main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(164) });
            main.ColumnDefinitions.Add(new ColumnDefinition());
            Put(root, main, 1, 0);
            main.Children.Add(Sidebar());
            var work = new Grid();
            work.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            work.RowDefinitions.Add(new RowDefinition());
            Put(main, work, 0, 1);
            var top = new DockPanel { Margin = new Thickness(29, 21, 30, 18) };
            day.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(day, Dock.Right);
            top.Children.Add(day);
            top.Children.Add(heading);
            work.Children.Add(top);
            Put(work, body, 1, 0);
            memoDelay.Tick += delegate { FlushMemo(); };
            Closed += delegate { FlushMemo(); };
            app.FormChanged += OnFormChanged;
            Closed += delegate { app.FormChanged -= OnFormChanged; };
            IsVisibleChanged += delegate { if (IsVisible) TrayPage = null; else FlushMemo(); };
            ShowPage("home");
        }

        private UIElement TitleBar()
        {
            var frame = new Border { Background = Brush("#FDFCFE"), BorderThickness = new Thickness(0, 0, 0, 1) };
            frame.BorderBrush=HouseTheme.Brush(Line,false,frame);
            var bar = new DockPanel { Height = 40, Background = Brushes.Transparent };
            frame.Child = bar;
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
                if (e.ClickCount == 2) ToggleMaximize();
                else DragMove();
            };
            var buttons = Horizontal();
            DockPanel.SetDock(buttons, Dock.Right);
            bar.Children.Add(buttons);
            nightShortcut=IconButton("moon","开启黑夜模式",ToggleNight);
            nightShortcut.Focusable=false;
            buttons.Children.Add(nightShortcut);UpdateNightShortcut();
            buttons.Children.Add(IconButton("tray", "最小化到系统托盘", delegate { TrayPage = current; Hide(); }));
            buttons.Children.Add(IconButton("min", "最小化", delegate { WindowState = WindowState.Minimized; }));
            buttons.Children.Add(IconButton("max", "切换最大化", ToggleMaximize));
            buttons.Children.Add(IconButton("close", "关闭面板", Close));
            var brand = Horizontal();
            brand.Margin = new Thickness(19, 0, 0, 0);
            brand.Children.Add(Glyph("moon", Accent, 15));
            var name = app.NameLabel(Label("", 14, Ink, true));
            name.MaxWidth=240;
            name.Margin = new Thickness(9, 0, 8, 0);
            brand.Children.Add(name);
            brand.Children.Add(Label("／  桌面伙伴", 12, Muted));
            bar.Children.Add(brand);
            return frame;
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        private void ToggleNight()
        {
            app.State.NightMode=!app.State.NightMode;
            HouseTheme.ApplyWindow(this,app.State.NightMode);
            UpdateNightShortcut();
            if(syncNightSwitch!=null)syncNightSwitch();
            app.Save();
        }
        private void UpdateNightShortcut()
        {
            string name=app.State.NightMode?"切换到日间模式":"开启黑夜模式";
            nightShortcut.Content=Glyph(app.State.NightMode?"sun":"moon",Accent,15);
            nightShortcut.ToolTip=name;AutomationProperties.SetName(nightShortcut,name);
        }

        private UIElement Sidebar()
        {
            var frame = new Border { Background = Brush("#F1EDF5"), BorderThickness = new Thickness(0, 0, 1, 0) };
            frame.BorderBrush=HouseTheme.Brush(Line,false,frame);
            var dock = new DockPanel { Margin = new Thickness(12, 23, 12, 15) };
            frame.Child = dock;
            var status = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            DockPanel.SetDock(status, Dock.Bottom);
            dock.Children.Add(status);
            var row = Horizontal();
            row.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = Brush("#739783") });
            var online = Label("桌宠运行中", 12, Ink, true);
            online.Margin = new Thickness(8, 0, 0, 0);
            row.Children.Add(online);
            status.Children.Add(row);
            clock.Margin = new Thickness(15, 4, 0, 0);
            status.Children.Add(clock);
            var menu = new StackPanel();
            dock.Children.Add(new ScrollViewer { Content = menu, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
            var emblem = new Border {
                Background = Brush("#E3D9EF"), CornerRadius = new CornerRadius(15), Width = 51, Height = 51,
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 0, 0, 7), Child = Glyph("moon", "#735299", 30)
            };
            menu.Children.Add(emblem);
            var brand = app.NameLabel(Label("", 27, Ink));
            brand.MaxWidth=135;
            brand.FontFamily = new FontFamily("Georgia");
            brand.FontWeight = FontWeights.SemiBold;
            brand.Margin = new Thickness(8, 0, 0, 29);
            menu.Children.Add(brand);
            for (int i = 0; i < PageKeys.Length; i++)
            {
                string key = PageKeys[i];
                var b = ButtonShell("", false);
                b.Height = 43;
                b.Margin = new Thickness(0, 0, 0, 5);
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.Padding = new Thickness(14, 0, 0, 0);
                var content = Horizontal();
                content.Children.Add(Glyph(NavIcons[i], Accent, 17));
                var label = Label(PageNames[i], 14, Ink);
                label.Margin = new Thickness(11, 0, 0, 0);
                content.Children.Add(label);
                b.Content = content;
                AutomationProperties.SetName(b, PageNames[i]);
                b.Click += delegate { ShowPage(key); };
                nav[key] = b;
                menu.Children.Add(b);
            }
            return frame;
        }

        public void ShowPage(string key)
        {
            int i = Array.IndexOf(PageKeys, key);
            if (i < 0) { key = "home"; i = 0; }
            if (current == "journal") FlushMemo();
            if (!pages.ContainsKey(key))
            {
                StackPanel view;
                switch (key) {
                    case "gallery": view = GalleryPage(); break;
                    case "echoes": view = EchoCourtyard(); break;
                    case "stickers": view = StickerPage(); break;
                    case "games": view = GamesPage(); break;
                    case "music": view = MusicPage(); break;
                    case "travel": view = TravelPage(); break;
                    case "weather": view = WeatherPage(); break;
                    case "planner": view = PlannerPage(); break;
                    case "focus": view = FocusPage(); break;
                    case "journal": view = JournalPage(); break;
                    case "settings": view = SettingsPage(); break;
                    default: view = HomePage(); break;
                }
                view.Margin = new Thickness(29, 0, 28, 24);
                view.MaxWidth = 1110;
                var scroll = new ScrollViewer { Content = view, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
                pages[key] = scroll;
                body.Children.Add(scroll);
            }
            foreach (var p in pages) p.Value.Visibility = p.Key == key ? Visibility.Visible : Visibility.Collapsed;
            foreach (var item in nav) item.Value.Background = item.Key == key ? Brush("#DED3EB") : Brushes.Transparent;
            current = key;
            heading.Text = PageNames[i];
            Refresh();
        }

        public void Refresh()
        {
            DateTime now = DateTime.Now;
            clock.Text = now.ToString("HH:mm");
            day.Text = now.ToString("M 月 d 日   dddd", CultureInfo.GetCultureInfo("zh-CN"));
            Action action;
            if (current != null && updates.TryGetValue(current, out action)) action();
        }

        void OnFormChanged()
        {
            RefreshGalleryForm();
            Refresh();
        }

        private StackPanel HomePage()
        {
            var page = new StackPanel();
            var hero = Hero("#EEE7F5", "#DAD2EE");
            hero.Height = 204;
            var pet = HeroArt(hero, "idle", 206);
            var intro = new StackPanel { Margin = new Thickness(23, 19, 0, 17), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            hero.Children.Add(intro);
            var name = app.NameLabel(Label("", 34, Ink, true));
            name.MaxWidth=320;
            intro.Children.Add(name);
            var state = Label("", 14, "#675875");
            state.Margin = new Thickness(0, 5, 0, 17);
            intro.Children.Add(state);
            var actions = new WrapPanel();
            intro.Children.Add(actions);
            actions.Children.Add(Pill("摸摸头", delegate { app.Act("pet"); Refresh(); }, true));
            actions.Children.Add(Pill("投喂", delegate { app.Act("feed"); Refresh(); }, false));
            actions.Children.Add(Pill("摘星", delegate { app.Act("play"); Refresh(); }, false));
            var sleep = Pill("小憩", delegate { app.Act(app.State.Sleeping ? "wake" : "sleep"); Refresh(); }, false);
            actions.Children.Add(sleep);
            page.Children.Add(FrameHero(hero));
            var meters = new UniformGrid { Columns = 3, Margin = new Thickness(-4, 13, -4, 15) };
            page.Children.Add(meters);
            var answer = new DockPanel();
            Border bubble = Frame(answer, "#F1EAF5", null, 12, new Thickness(10, 2, 4, 2));
            var portrait = new Image { Width = 49, Height = 53, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapScalingMode(portrait, BitmapScalingMode.HighQuality);
            DockPanel.SetDock(portrait, Dock.Left); answer.Children.Add(portrait);
            var dismiss = IconButton("close", "收起属性回应", delegate { bubble.Visibility = Visibility.Collapsed; });
            DockPanel.SetDock(dismiss, Dock.Right); answer.Children.Add(dismiss);
            var words = Label("", 14, Ink);
            words.TextWrapping = TextWrapping.Wrap;
            AutomationProperties.SetName(words, "属性回应");
            answer.Children.Add(words);
            bubble.Margin = new Thickness(0, -6, 0, 12); bubble.Visibility = Visibility.Collapsed;
            page.Children.Add(bubble);
            actions.Children.Insert(0,Pill("打个招呼", delegate {
                string pose;
                words.Text=app.GreetingOnRequest(false,out pose);
                app.ShowArt(portrait,pose);
                bubble.Visibility=Visibility.Visible;
            },false));
            actions.MaxWidth=380;
            Action<string> ask = delegate(string meter) {
                string pose;
                words.Text = app.AskCareMeter(meter, out pose);
                app.ShowArt(portrait,pose);
                bubble.Visibility = Visibility.Visible;
            };
            page.IsVisibleChanged += delegate { if (!page.IsVisible) bubble.Visibility = Visibility.Collapsed; };
            var bond = Meter(meters, "亲密度", "#A87596", ask);
            var energy = Meter(meters, "精力", "#8974AF", ask);
            var fullness = Meter(meters, "饱腹感", "#699488", ask);
            var formRow = new DockPanel { LastChildFill=true };
            var formButton=Pill(app.SwitchFormLabel,delegate { app.SetForm(!app.MatureForm); },false);
            DockPanel.SetDock(formButton,Dock.Right);
            formRow.Children.Add(formButton);
            var formLabel=Label("",15,Ink,true);
            formRow.Children.Add(formLabel);
            page.Children.Add(Card(formRow));
            var chat = new ConversationView(app);
            page.Children.Add(Card(chat));
            var shortcuts = new UniformGrid { Columns = 2, Margin = new Thickness(-4, 15, -4, 0) };
            page.Children.Add(shortcuts);
            var focusHint = Shortcut(shortcuts, "timer", "专注时钟", delegate { ShowPage("focus"); });
            var taskHint = Shortcut(shortcuts, "journal", "我的待办", delegate { ShowPage("journal"); });
            Shortcut(shortcuts, "post", "旅行手记", delegate { ShowPage("travel"); }).Text = "一起出门，寄一张明信片";
            Shortcut(shortcuts, "moon", "听个故事", OpenStoryReader).Text = "选一个故事，决定下一页";
            Shortcut(shortcuts, "games", "游戏室", delegate {ShowPage("games");}).Text = "一起摘星、引水，也能合奏风铃和琴";
            Shortcut(shortcuts, "music", "唱片室", delegate {ShowPage("music");}).Text = "听本地歌曲，或去酷狗找歌";
            Shortcut(shortcuts, "sticker", "聊天表情册", delegate {ShowPage("stickers");}).Text = "挑一张表情，带到聊天里";
            var sky = Shortcut(shortcuts, "sky", "窗边天气", delegate { ShowPage("weather"); });
            Shortcut(shortcuts, "calendar", "日历与闹钟", delegate { ShowPage("planner"); }).Text = "翻月历、记日程、设闹钟";
            string lastPose = "idle";
            updates["home"] = delegate {
                var s = app.State;
                formLabel.Text = s.MatureForm ? "当前形态　成熟龙娘" : "当前形态　Q 版龙娘";
                formButton.Content=app.SwitchFormLabel;
                AutomationProperties.SetName(formButton,app.SwitchFormLabel);
                chat.Refresh();
                focusHint.Text = app.FocusStatus == "idle" ? "开始一段专注时光" : (app.FocusStatus == "paused" ? "已暂停 · " : "进行中 · ") + app.FocusClock;
                var pending = s.Tasks.FirstOrDefault(t => !t.Done);
                taskHint.Text = pending == null ? "记下一件想做的事" : pending.Text;
                bond(s.Bond); energy(s.Energy); fullness(s.Fullness);
                sky.Text = app.WeatherSummary;
                if (IsVisible) app.AutoRefreshWeather();
                string pat=app.TouchPreview;
                string pose = pat ?? app.CarePose;
                if (pose != lastPose) { app.ShowArt(pet,pose); lastPose = pose; }
                state.Text = pat==null?app.CareCaption:app.TouchPreviewWords;
                state.TextWrapping = TextWrapping.Wrap;
                state.MaxWidth = hero.ActualWidth > 0 ? Math.Max(150, hero.ActualWidth - 250) : 285;
                sleep.Content = s.Sleeping ? "唤醒" : "小憩";
                AutomationProperties.SetName(sleep, (string)sleep.Content);
            };
            return page;
        }

        private static TextBlock Shortcut(Panel parent, string icon, string title, Action open)
        {
            var button = ButtonShell(title, false);
            button.Background = Brushes.Transparent; button.Padding = new Thickness(0);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(4, 0, 4, 6); button.Click += delegate { open(); };
            var row = new DockPanel();
            var chevron = Glyph("next", Muted, 14);
            DockPanel.SetDock(chevron, Dock.Right); row.Children.Add(chevron);
            var mark = Frame(Glyph(icon, Accent, 18), Soft, null, 9, new Thickness(8));
            mark.VerticalAlignment = VerticalAlignment.Center; mark.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(mark, Dock.Left); row.Children.Add(mark);
            var copy = new StackPanel(); row.Children.Add(copy);
            copy.Children.Add(Label(title, 14, Ink, true));
            var detail = Label("", 12, Muted); detail.TextTrimming = TextTrimming.CharacterEllipsis;
            detail.Margin = new Thickness(0, 4, 3, 0); copy.Children.Add(detail);
            button.Content = Frame(row, "#FFFFFF", Line, 12, new Thickness(14, 13, 12, 13));
            parent.Children.Add(button);
            return detail;
        }

        private static bool ImeComposing(KeyEventArgs e) { return e.ImeProcessedKey != Key.None; }

        private sealed class ConversationView : StackPanel
        {
            private readonly Companion app;
            private readonly TextBlock mode = Label("", 12, Accent);
            private readonly Button open;
            private readonly DockPanel linkedActions = new DockPanel { Margin = new Thickness(0, 5, 0, 1) };
            private readonly Button cancel = ButtonShell("取消排队", false);
            private readonly Button reconnect = ButtonShell("重连并检查", false);
            private readonly Button enqueue = ButtonShell("排队发送", false);
            private readonly Button restore = ButtonShell("取回上次原文", false);
            private readonly Button reviewed = ButtonShell("已核对，允许再发", false);
            private readonly TextBlock sync = Label("", 12, Muted);
            private readonly TextBlock notice = Label("", 13, "#865A49");
            private readonly TextBlock destination = Label("", 12, Muted);
            private readonly TextBox input = Entry("给桌宠发消息", false);
            private readonly Button submit = ButtonShell("发送", true);
            private readonly ScrollViewer viewport = new ScrollViewer {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxHeight = 240,
                Margin = new Thickness(0, 10, 0, 4)
            };
            private StackPanel local;
            private readonly Dictionary<string, StackPanel> localPages = new Dictionary<string, StackPanel>();
            private readonly StackPanel shared = new StackPanel();
            private readonly Dictionary<string, string> drafts = new Dictionary<string, string>();
            private readonly Dictionary<string, string> recoveredDrafts = new Dictionary<string, string>();
            private readonly List<string> visibleIds = new List<string>();
            private string provider;
            private string conversation;
            private int revision = int.MinValue;
            private bool sendingLocal, sendingShared, canceling, reconnecting;
            private bool offerQueue;
            private string sharedNotice = "";
            private HashSet<string> awaitingReplyAfter;
            private string submittedText = "";

            public ConversationView(Companion app)
            {
                this.app = app;
                var title = Section("", mode);
                app.NameLabel((TextBlock)title.Children[1], "和{0}说说话");
                Children.Add(title);
                open = Pill("打开原聊天", delegate {
                    if (app.UsesChatGpt) app.OpenChatGpt();
                    else if (app.State.Provider=="codex") app.OpenLinkedThread();
                }, false);
                open.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(open, Dock.Right);
                linkedActions.Children.Add(open);
                reconnect.Margin = new Thickness(8,0,0,0);
                DockPanel.SetDock(reconnect,Dock.Right);
                linkedActions.Children.Add(reconnect);
                reconnect.Click += async delegate {
                    if (reconnecting) return;
                    reconnecting = true;
                    bool web = app.UsesChatGpt;
                    string target=conversation;
                    sharedNotice = web ? "正在读取这段 ChatGPT 聊天…" : "正在重建连接并读取原聊天的模型目录…";
                    Refresh();
                    try {
                        string result=web ? await app.RefreshChatGptAsync() : await app.ReconnectSharedAsync();
                        if (target==conversation) sharedNotice=result ?? "";
                    }
                    catch (Exception) { if (target==conversation) sharedNotice="未能读取原聊天，请打开原聊天检查连接。"; }
                    finally { reconnecting = false; Refresh(); }
                };
                destination.TextWrapping = TextWrapping.Wrap;
                linkedActions.Children.Add(destination);
                Children.Add(linkedActions);
                Children.Add(viewport);
                sync.TextWrapping = TextWrapping.Wrap;
                notice.TextWrapping = TextWrapping.Wrap;
                notice.Margin = new Thickness(0, 4, 0, 1);
                var delivery = new DockPanel();
                cancel.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(cancel, Dock.Right);
                delivery.Children.Add(cancel); delivery.Children.Add(sync);
                Children.Add(delivery); Children.Add(notice);
                enqueue.HorizontalAlignment = HorizontalAlignment.Left;
                enqueue.ToolTip = "把当前文字直接放入原聊天队列。若原窗口仍有同一份草稿，请只发送一次。";
                enqueue.Click += delegate { Send(true); };
                Children.Add(enqueue);
                reviewed.HorizontalAlignment=HorizontalAlignment.Left;
                reviewed.ToolTip="请先打开原聊天核对送达情况。确认后，会恢复发送按钮。";
                reviewed.Click+=delegate {
                    if(!app.UsesChatGpt || !app.ChatGptPending) return;
                    app.AcknowledgeChatGptPending();
                    sharedNotice=""; Refresh();
                };
                Children.Add(reviewed);
                restore.HorizontalAlignment = HorizontalAlignment.Left;
                Children.Add(restore);
                restore.Click += delegate {
                    // Swap the texts so any newer draft remains recoverable as well.
                    string saved;
                    if (!recoveredDrafts.TryGetValue(conversation,out saved)) return;
                    recoveredDrafts[conversation]=input.Text;
                    input.Text = saved;
                    input.CaretIndex = input.Text.Length; input.Focus(); Refresh();
                };
                cancel.Click += async delegate {
                    if (canceling || !app.CanCancelQueued) return;
                    string target=conversation;
                    canceling = true;
                    Refresh();
                    try { await app.CancelQueuedAsync(); }
                    catch (Exception) { if(target==conversation) sharedNotice = "暂时无法取消排队，请打开原聊天查看消息状态。"; }
                    finally { canceling = false; Refresh(); }
                };
                input.MaxLength = 6000;
                var composer = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
                submit.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(submit, Dock.Right);
                composer.Children.Add(submit); composer.Children.Add(input);
                Children.Add(composer);
                submit.Click += delegate { Send(); };
                input.KeyDown += delegate(object sender, KeyEventArgs e) {
                    if (e.Key != Key.Enter || ImeComposing(e)) return;
                    e.Handled = true;
                    Send();
                };
                Refresh();
            }

            public void Refresh()
            {
                bool codex = app.State.Provider=="codex", web = app.UsesChatGpt;
                bool linked = codex || web;
                string target = app.State.Provider+"|"+(codex ? app.State.LinkedThread : web ? app.ChatGptTarget :
                    app.State.Provider=="openai" ? app.State.OpenAIModel : app.State.Provider=="ollama" ? app.State.OllamaModel : "");
                if (conversation!=target) {
                    if (conversation != null) drafts[conversation] = input.Text;
                    conversation=target;
                    provider = app.State.Provider;
                    open.Content=provider=="instant" ? "打开桌面端" : "打开原聊天";
                    AutomationProperties.SetName(open,(string)open.Content);
                    string draft;
                    input.Text = drafts.TryGetValue(target, out draft) ? draft : "";
                    input.CaretIndex = input.Text.Length;
                    visibleIds.Clear(); shared.Children.Clear();
                    submittedText=sharedNotice=""; awaitingReplyAfter=null; offerQueue=false;
                    if (!linked && !localPages.TryGetValue(target,out local)) {
                        local=new StackPanel();
                        localPages.Add(target,local);
                        AddBubble(local,"我把翅膀收好啦。要聊一会儿，还是让我陪你专注？",false);
                    }
                    viewport.Content = linked ? shared : local;
                    linkedActions.Visibility = linked ? Visibility.Visible : Visibility.Collapsed;
                    string url=app.State.ChatGptUrl ?? "";
                    destination.Text = provider=="instant" ? "在 ChatGPT 桌面端打开已配对的专属聊天，保持「即时」即可在这里收发。" : web ? "ChatGPT 会话 "+(url.Length>8 ? "…"+url.Substring(url.Length-8) : url)+"。首次使用请打开原聊天登录。" :
                        "消息会发到已绑定的 Codex 聊天。发送时可能会短暂切到那个窗口。";
                    destination.ToolTip=provider=="instant" ? "使用桌面端已登录的普通 ChatGPT 聊天" : web ? url : app.State.LinkedThread;
                    if (linked) revision = int.MinValue;
                    ScrollToLatest(linked);
                }
                mode.Text = app.ChatModeLabel;
                if (linked) {
                    string recovered = web ? app.TakeChatGptDraft() : app.TakeRecoveredDraft();
                    if (!string.IsNullOrEmpty(recovered)) RestoreDraft(target,recovered);
                }
                string previous;
                restore.Visibility = linked && recoveredDrafts.TryGetValue(target,out previous) && !string.IsNullOrEmpty(previous) ? Visibility.Visible : Visibility.Collapsed;
                int latestRevision = web ? app.ChatGptRevision : app.SharedRevision;
                if (linked && revision != latestRevision) {
                    SyncHistory(web ? app.ChatGptLines : app.SharedHistory);
                    revision=latestRevision;
                }
                bool busy = linked ? sendingShared || (web ? app.ChatGptBusy : app.SharedBusy) || reconnecting : sendingLocal;
                enqueue.Visibility = codex && offerQueue && !busy ? Visibility.Visible : Visibility.Collapsed;
                bool pending=web && app.ChatGptPending;
                reviewed.Visibility=pending ? Visibility.Visible : Visibility.Collapsed;
                reviewed.IsEnabled=!busy;
                submit.IsEnabled = !busy && !pending;
                submit.Content = busy ? "等待中" : pending ? "待核对" : codex && !string.IsNullOrEmpty(submittedText) && input.Text.Trim() == submittedText && sharedNotice.Length > 0 ? "重试发送" : "发送";
                reconnect.IsEnabled = !sendingShared && !canceling && !reconnecting && (!web || !app.ChatGptBusy);
                reconnect.Content = reconnecting ? "连接中…" : web ? "同步聊天" : "重连并检查";
                AutomationProperties.SetName(reconnect,(string)reconnect.Content);
                AutomationProperties.SetName(submit, busy ? "等待回复" : (string)submit.Content);
                string status = web ? app.ChatGptStatus : codex ? app.SharedSyncStatus : "";
                if (linked && sendingShared && string.IsNullOrWhiteSpace(status)) status = "正在等当前聊天回复…";
                sync.Text = status;
                sync.Visibility = string.IsNullOrWhiteSpace(status) ? Visibility.Collapsed : Visibility.Visible;
                cancel.Visibility = codex && app.CanCancelQueued ? Visibility.Visible : Visibility.Collapsed;
                cancel.IsEnabled = !canceling;
                notice.Text = linked && sharedNotice!=status ? sharedNotice : "";
                notice.Visibility = notice.Text.Length>0 ? Visibility.Visible : Visibility.Collapsed;
            }

            private void SyncHistory(IList<SharedLine> history)
            {
                var lines = history.Where(line => (line.Role == "user" || line.Role == "assistant") &&
                    !string.IsNullOrWhiteSpace(line.Text)).ToList();
                bool atEnd = viewport.ScrollableHeight - viewport.VerticalOffset < 10;
                int same = 0;
                while (same < lines.Count && same < visibleIds.Count &&
                    visibleIds[same] == lines[same].Id &&
                    (string)((FrameworkElement)shared.Children[same]).Tag == lines[same].Text) same++;
                if (same != visibleIds.Count || same != lines.Count) {
                    shared.Children.RemoveRange(same, visibleIds.Count - same);
                    visibleIds.RemoveRange(same, visibleIds.Count - same);
                    for (int i = same; i < lines.Count; i++) {
                        var line = lines[i];
                        var bubble = AddBubble(shared, line.Text, line.Role == "user");
                        bubble.Tag = line.Text;
                        visibleIds.Add(line.Id);
                    }
                    if (atEnd) ScrollToLatest(true);
                }
                if (awaitingReplyAfter != null && lines.Any(line => line.Role == "assistant" &&
                    !awaitingReplyAfter.Contains(line.Id) && line.Text.Trim() == sharedNotice.Trim())) {
                    sharedNotice = "";
                    awaitingReplyAfter = null;
                }
            }

            private async void Send(bool queueOnly = false)
            {
                Refresh();
                string text = input.Text.Trim();
                if (text.Length == 0 || !submit.IsEnabled) return;
                bool web=app.UsesChatGpt, codex=provider=="codex";
                bool linked=web || codex;
                string target=conversation;
                StackPanel localTarget=local;
                HashSet<string> before = null;
                if (linked) {
                    if (codex) before = new HashSet<string>(app.SharedHistory.Select(line => line.Id));
                    sendingShared = true;
                    offerQueue = false;
                    submittedText = text;
                    sharedNotice = "";
                    awaitingReplyAfter = null;
                } else {
                    sendingLocal = true;
                    AddBubble(localTarget, text, true);
                }
                input.Clear();
                Refresh();
                ScrollToLatest(linked);
                try {
                    string answer = web ? await app.SendChatGptAsync(text) :
                        codex && queueOnly ? await app.QueueSharedDraftAsync(text) : await app.ReplyAsync(text);
                    if (web) {
                        if (!string.IsNullOrWhiteSpace(answer)) {
                            RestoreDraft(target,text);
                            if (target==conversation) sharedNotice=answer;
                        }
                    } else if (codex && target==conversation && !string.IsNullOrWhiteSpace(answer)) {
                        bool received = app.SharedHistory.Any(line => line.Role == "assistant" &&
                            !before.Contains(line.Id) && line.Text.Trim() == answer.Trim());
                        if (!received) {
                            sharedNotice = answer;
                            awaitingReplyAfter = before;
                            offerQueue = !queueOnly && !app.SharedBusy;
                        }
                    } else if (!linked) AddBubble(localTarget, answer, false);
                } catch (Exception) {
                    if (linked) {
                        RestoreDraft(target,text);
                        if(target==conversation) sharedNotice = "连接暂时中断，原文已保留。请打开原聊天确认消息是否送达。";
                    } else AddBubble(localTarget, "这一条没能送达。请检查对话连接后重试。", false);
                } finally {
                    if (linked) {
                        sendingShared = false;
                        if (codex && target==conversation && sharedNotice.Length>0 && !app.SharedBusy &&
                            !app.SharedHistory.Any(line=>line.Role=="user" && !before.Contains(line.Id) && line.Text.Trim()==text))
                            RestoreDraft(target,text);
                    } else {
                        sendingLocal = false;
                        while (localTarget.Children.Count > 80) localTarget.Children.RemoveAt(0);
                    }
                    Refresh();
                    if (!linked) ScrollToLatest(false);
                }
            }

            private void RestoreDraft(string key, string text)
            {
                if (conversation == key) {
                    if (input.Text.Length == 0) { input.Text = text; input.CaretIndex = text.Length; }
                    else if (input.Text != text) recoveredDrafts[key] = text;
                } else {
                    string existing;
                    if (!drafts.TryGetValue(key, out existing) || existing.Length == 0) drafts[key] = text;
                    else if (existing!=text) recoveredDrafts[key]=text;
                }
            }

            private void ScrollToLatest(bool linked)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate {
                    if (viewport.Content == (linked ? shared : local)) viewport.ScrollToEnd();
                }));
            }
        }

        private static Border AddBubble(Panel list, string text, bool mine)
        {
            var t = Label(text, 13, mine ? "#FFFFFF" : Ink);
            t.TextWrapping = TextWrapping.Wrap;
            var b = new Border {
                Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(11), MaxWidth = 448,
                Margin = new Thickness(mine ? 22 : 0, 0, mine ? 0 : 22, 5),
                HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                Background = Brush(mine ? "#80649E" : "#F2EFF5"), Child = t
            };
            AutomationProperties.SetName(b, (mine ? "我：" : "桌宠：") + text);
            var menu = new ContextMenu();
            var copy = new MenuItem { Header = "复制消息" };
            copy.Click += delegate {
                try { Clipboard.SetText(text); }
                catch (System.Runtime.InteropServices.ExternalException) {
                    MessageBox.Show("剪贴板正被其他程序使用，请稍后再试。", "复制消息");
                }
            };
            menu.Items.Add(copy); b.ContextMenu = menu;
            list.Children.Add(b);
            return b;
        }

        private static Action<int> Meter(Panel parent, string title, string tint, Action<string> ask)
        {
            var box = new StackPanel();
            var f = Frame(box, "#FFFFFF", Line, 12, new Thickness(13, 11, 13, 11));
            var button = ButtonShell("问问" + title, false);
            button.Padding = new Thickness(0); button.Margin = new Thickness(4, 0, 4, 0);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Background = Brushes.Transparent; button.Content = f;
            button.ToolTip = "问问她的" + title;
            button.Click += delegate { ask(title); };
            parent.Children.Add(button);
            var strip = new DockPanel();
            box.Children.Add(strip);
            var arrow = Glyph("next", Muted, 10);
            arrow.Margin = new Thickness(5, 0, 0, 0);
            DockPanel.SetDock(arrow, Dock.Right); strip.Children.Add(arrow);
            var num = Label("", 15, Ink, true);
            DockPanel.SetDock(num, Dock.Right);
            strip.Children.Add(num);
            strip.Children.Add(Label(title, 12, Muted));
            var track = new Grid { Height = 4, Margin = new Thickness(0, 8, 0, 0) };
            track.Children.Add(Frame(null, "#EFEBF2", null, 2, new Thickness(0)));
            var fill = Frame(null, tint, null, 2, new Thickness(0));
            fill.HorizontalAlignment = HorizontalAlignment.Left;
            track.Children.Add(fill);
            box.Children.Add(track);
            int value = 0;
            Action draw = delegate { fill.Width = track.ActualWidth * Math.Min(100, Math.Max(0, value)) / 100.0; };
            track.SizeChanged += delegate { draw(); };
            return delegate(int next) {
                value = next; num.Text = next.ToString(); draw();
                AutomationProperties.SetHelpText(button,title + " " + value + " / 100，点击听她回应");
            };
        }

        private StackPanel FocusPage()
        {
            var page = new StackPanel();
            var hero = Hero("#EAE4F1", "#E1D9EF");
            hero.Height = 263;
            HeroArt(hero, "focus", 252);
            var content = new StackPanel { Margin = new Thickness(24, 21, 0, 16), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            hero.Children.Add(content);
            var mode = Label("", 14, Accent, true);
            content.Children.Add(mode);
            var readout = Label("", 51, Ink);
            readout.FontFamily = new FontFamily("Consolas");
            readout.Margin = new Thickness(0, 8, 0, 10);
            content.Children.Add(readout);
            int duration = 25;
            var commands = new WrapPanel();
            var go = Pill("开始专注", delegate {
                if (app.FocusStatus == "idle") app.StartFocus(duration);
                else app.ToggleFocusPause();
                Refresh();
            }, true);
            var stop = Pill("结束本轮", delegate { app.StopFocus(); Refresh(); }, false);
            commands.Children.Add(go); commands.Children.Add(stop);
            content.Children.Add(commands);
            page.Children.Add(FrameHero(hero));
            var choices = new StackPanel();
            var holder = Card(choices);
            holder.Margin = new Thickness(0, 15, 0, 15);
            page.Children.Add(holder);
            choices.Children.Add(Section("专注时长", "分钟"));
            var timings = new WrapPanel { Margin = new Thickness(0, 13, 0, 0) };
            choices.Children.Add(timings);
            var presets = new Dictionary<int, Button>();
            foreach (int n in new int[] { 5, 15, 25, 45, 50 })
            {
                int selected = n;
                var b = Pill(n.ToString(), delegate { duration = selected; Refresh(); }, false);
                b.MinWidth = 48;
                presets[n] = b;
                timings.Children.Add(b);
            }
            var customLabel = Label("自定义（1–180）", 12, Muted);
            customLabel.Margin = new Thickness(8, 0, 6, 0); timings.Children.Add(customLabel);
            var custom = Entry("自定义专注时长，1 到 180 分钟", false);
            custom.MaxLength = 3; custom.Width = 54; custom.Text = duration.ToString();
            custom.HorizontalContentAlignment = HorizontalAlignment.Center; timings.Children.Add(custom);
            bool selectingPreset = false, validDuration = true;
            custom.TextChanged += delegate {
                if (selectingPreset) return;
                int value;
                validDuration = int.TryParse(custom.Text, out value) && value >= 1 && value <= 180;
                if (validDuration) duration = value;
                custom.BorderBrush = HouseTheme.Brush(validDuration ? "#D6CFDF" : "#B16273",false,custom);
                Refresh();
            };
            foreach (var p in presets) p.Value.Click += delegate {
                selectingPreset = true; custom.Text = duration.ToString(); selectingPreset = false;
                validDuration = true; custom.BorderBrush = HouseTheme.Brush("#D6CFDF",false,custom); Refresh();
            };
            var totals = new UniformGrid { Columns = 2 };
            var count = Stat(totals, "完成轮数");
            var minutes = Stat(totals, "累计专注");
            page.Children.Add(totals);
            updates["focus"] = delegate {
                string st = app.FocusStatus;
                bool idle = st == "idle";
                mode.Text = idle ? "准备专注" : st == "paused" ? "已暂停" : "专注进行中";
                readout.Text = idle ? (validDuration ? duration.ToString("00") + ":00" : "––:––") : app.FocusClock;
                go.Content = idle ? "开始专注" : st == "paused" ? "继续" : "暂停";
                AutomationProperties.SetName(go, (string)go.Content);
                go.IsEnabled = !idle || validDuration;
                stop.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
                timings.IsEnabled = idle;
                foreach (var p in presets) {
                    p.Value.Background = Brush(p.Key == duration ? "#E8DCF2" : Soft);
                    p.Value.Foreground = TextBrush(p.Key == duration ? Accent : Ink);
                }
                count.Text = app.State.FocusCount.ToString() + " 次";
                minutes.Text = app.State.FocusMinutes.ToString() + " 分钟";
            };
            return page;
        }

        private static TextBlock Stat(Panel grid, string title)
        {
            var box = new StackPanel();
            var card = Card(box);
            card.Margin = new Thickness(grid.Children.Count > 0 ? 6 : 0, 0, grid.Children.Count > 0 ? 0 : 6, 0);
            grid.Children.Add(card);
            box.Children.Add(Label(title, 13, Muted));
            var value = Label("", 25, Ink, true);
            value.Margin = new Thickness(0, 4, 0, 0);
            box.Children.Add(value);
            return value;
        }

        private StackPanel JournalPage()
        {
            var page = new StackPanel();
            var tasks = new StackPanel();
            page.Children.Add(Card(tasks));
            var tally = Label("", 12, Muted);
            tasks.Children.Add(Section("待办清单", tally));
            var add = new DockPanel { Margin = new Thickness(0, 14, 0, 10) };
            tasks.Children.Add(add);
            var input = Entry("新待办事项", false);
            input.MaxLength = 250;
            Action append = delegate {
                string value = input.Text.Trim();
                if (value.Length == 0) return;
                app.AddTask(value); input.Clear(); Refresh();
            };
            var b = Primary("添加", append);
            b.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(b, Dock.Right);
            add.Children.Add(b); add.Children.Add(input);
            input.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.Key == Key.Enter && !ImeComposing(e)) { e.Handled = true; append(); } };
            var list = new StackPanel();
            tasks.Children.Add(list);
            Action refreshNudges = AddJournalReminders(page);
            var notebook = new StackPanel();
            var noteCard = Card(notebook); noteCard.Margin = new Thickness(0, 15, 0, 0);
            page.Children.Add(noteCard);
            var noteStatus = Label("自动保存在本机", 12, Muted);
            notebook.Children.Add(Section("随手记", noteStatus));
            var memo = Entry("随手记", true);
            memo.Text = app.State.Note ?? "";
            memo.MinHeight = 138;
            memo.MaxHeight = 370;
            memo.Margin = new Thickness(0, 13, 0, 0);
            notebook.Children.Add(memo);
            memo.TextChanged += delegate {
                app.State.EditJournalNote(memo.Text, DateTime.UtcNow);
                memoDirty = true;
                noteStatus.Text = "正在记录…";
                memoDelay.Stop(); memoDelay.Start();
            };
            var noteActions = new WrapPanel { Margin = new Thickness(0, 7, 0, 0) };
            var remember = new CheckBox { Content = "提醒我回看这页", IsChecked = app.State.RemindAboutNote,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            remember.Click += delegate { app.State.RemindAboutNote = remember.IsChecked == true; app.Save(); };
            var copyTask = Pill("选中文字加入待办", delegate {
                if (!string.IsNullOrWhiteSpace(memo.SelectedText)) { app.AddTask(memo.SelectedText); Refresh(); }
            }, false);
            copyTask.IsEnabled = false;
            memo.SelectionChanged += delegate { copyTask.IsEnabled = !string.IsNullOrWhiteSpace(memo.SelectedText); };
            noteActions.Children.Add(remember); noteActions.Children.Add(copyTask); notebook.Children.Add(noteActions);
            string signature = null;
            updates["journal"] = delegate {
                refreshNudges();
                if (!memoDirty) noteStatus.Text = "自动保存在本机";
                var entries = app.State.Tasks;
                string next = String.Join("|", entries.Select(x => x.Id + ":" + x.Done + ":" + x.SkipReminders + ":" + x.Text.Length + ":" + x.Text).ToArray());
                if (signature == next) return;
                signature = next;
                tally.Text = entries.Count(x => x.Done) + " / " + entries.Count + " 已完成";
                list.Children.Clear();
                if (entries.Count == 0) {
                    var empty = Label("今天有什么想做的事？在上方写下第一项吧。", 13, Muted);
                    empty.TextWrapping = TextWrapping.Wrap;
                    empty.Margin = new Thickness(1, 7, 0, 4);
                    list.Children.Add(empty);
                }
                foreach (var task in entries) {
                    int id = task.Id;
                    var item = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                    var delete = IconButton("close", "移除待办：" + task.Text, delegate { app.RemoveTask(id); Refresh(); });
                    delete.Width = 30; delete.Height = 30;
                    DockPanel.SetDock(delete, Dock.Right); item.Children.Add(delete);
                    if (!task.Done) {
                        var mute = IconButton(task.SkipReminders ? "belloff" : "bell",
                            (task.SkipReminders ? "恢复提醒：" : "这项不提醒：") + task.Text, delegate {
                                task.SkipReminders = !task.SkipReminders; app.Save(); Refresh();
                            });
                        mute.Width = 30; mute.Height = 30;
                        DockPanel.SetDock(mute, Dock.Right); item.Children.Add(mute);
                    }
                    var text = Label(task.Text, 14, task.Done ? Muted : Ink);
                    text.TextWrapping = TextWrapping.Wrap;
                    if (task.Done) text.TextDecorations = TextDecorations.Strikethrough;
                    var tick = new CheckBox {
                        IsChecked = task.Done, Content = text, VerticalAlignment = VerticalAlignment.Center,
                        VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(5, 3, 0, 3), Cursor = Cursors.Hand
                    };
                    AutomationProperties.SetName(tick, task.Text);
                    tick.Click += delegate { app.ToggleTask(id); Refresh(); };
                    item.Children.Add(tick); list.Children.Add(item);
                }
            };
            return page;
        }

        private void FlushMemo()
        {
            memoDelay.Stop();
            if (!memoDirty) return;
            app.Save();
            memoDirty = false;
        }

        private StackPanel SettingsPage()
        {
            var page = new StackPanel();
            page.Children.Add(NamingCard());
            var display = new StackPanel();
            page.Children.Add(Card(display));
            display.Children.Add(Section("桌面显示", ""));
            var sizeLabel = Label("", 13, Accent, true);
            var sizes = new DockPanel { Margin = new Thickness(0, 17, 0, 4) };
            DockPanel.SetDock(sizeLabel, Dock.Right); sizes.Children.Add(sizeLabel);
            sizes.Children.Add(Label("角色大小", 14, Ink)); display.Children.Add(sizes);
            bool syncing = false;
            var scale = new Slider {
                Minimum = 0.5, Maximum = 2, TickFrequency = .05, IsSnapToTickEnabled = true,
                SmallChange = .05, LargeChange = .1, Value = app.State.Scale, Margin = new Thickness(1, 6, 1, 8)
            };
            AutomationProperties.SetName(scale, "角色大小");
            display.Children.Add(scale);
            scale.ValueChanged += delegate {
                if (syncing) return;
                app.State.Scale = scale.Value; app.ApplySettings();
                sizeLabel.Text = Math.Round(scale.Value * 100) + "%";
            };
            var switches = new List<Action>();
            switches.Add(Setting(display,"成熟形态","切换龙娘的外形、动作与说话方式",delegate{return app.MatureForm;},delegate{app.SetForm(!app.MatureForm);}));
            syncNightSwitch=Setting(display,"黑夜模式","将陪伴小屋切换为黑底浅色字",delegate{return app.State.NightMode;},ToggleNight);
            switches.Add(syncNightSwitch);
            switches.Add(Setting(display, "窗口置顶", "让她陪在其他窗口前面", delegate { return app.State.AlwaysOnTop; }, delegate { app.State.AlwaysOnTop = !app.State.AlwaysOnTop; app.ApplySettings(); }));
            switches.Add(Setting(display, "鼠标穿透", "开启后，可从系统托盘恢复鼠标互动", delegate { return app.State.PassThrough; }, app.TogglePassThrough));
            switches.Add(Setting(display, "登录 Windows 后启动", "使用当前 Windows 账户登录后，自动唤起桌宠", delegate { return app.StartsWithWindows; }, app.ToggleWindowsStartup));
            var resetRow = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var reset = Pill("归位", app.ResetPosition, false); reset.Margin = new Thickness(0);
            DockPanel.SetDock(reset, Dock.Right); resetRow.Children.Add(reset);
            resetRow.Children.Add(Label("恢复桌宠位置", 14, Ink));
            display.Children.Add(resetRow);
            var behavior = new StackPanel(); var second = Card(behavior);
            second.Margin = new Thickness(0, 15, 0, 0); page.Children.Add(second);
            behavior.Children.Add(Section("陪伴偏好", ""));
            var frequency=new ComboBox {MinWidth=94,Padding=new Thickness(5,3,5,3),ItemsSource=PetState.RoamLabels};
            AutomationProperties.SetName(frequency,"漫游频率");
            var rateRow=new DockPanel {Margin=new Thickness(0,9,0,5)};
            var rateHint=Label("",12,Muted);rateHint.Margin=new Thickness(0,3,10,0);rateHint.TextWrapping=TextWrapping.Wrap;
            var rateText=new StackPanel();
            rateText.Children.Add(Label("漫游频率",14,Ink));rateText.Children.Add(rateHint);
            DockPanel.SetDock(frequency,Dock.Right);rateRow.Children.Add(frequency);rateRow.Children.Add(rateText);
            frequency.SelectionChanged+=delegate {
                if(!syncing && frequency.SelectedIndex>=0 && frequency.SelectedIndex!=app.State.RoamFrequency) {
                    app.State.RoamFrequency=frequency.SelectedIndex;app.ApplySettings();
                }
            };
            switches.Add(Setting(behavior, "自由漫游", "允许她在桌面上散步和飞行", delegate { return app.State.Roam; }, delegate { app.State.Roam = !app.State.Roam; app.ApplySettings(); }));
            behavior.Children.Add(rateRow);
            var actionFrequency=new ComboBox {MinWidth=94,Padding=new Thickness(5,3,5,3),ItemsSource=PetState.ActionRates};
            AutomationProperties.SetName(actionFrequency,"自主动作频率");
            var actionRow=new DockPanel {Margin=new Thickness(0,9,0,5)};
            var actionText=new StackPanel(); var actionHint=Label("",12,Muted);
            actionHint.TextWrapping=TextWrapping.Wrap; actionHint.Margin=new Thickness(0,3,10,0);
            actionText.Children.Add(Label("自主动作频率",14,Ink)); actionText.Children.Add(actionHint);
            DockPanel.SetDock(actionFrequency,Dock.Right); actionRow.Children.Add(actionFrequency); actionRow.Children.Add(actionText);
            behavior.Children.Add(actionRow);
            actionFrequency.SelectionChanged+=delegate {
                if(!syncing && actionFrequency.SelectedIndex>=0 && actionFrequency.SelectedIndex!=app.State.ActionFrequency) {
                    app.State.ActionFrequency=actionFrequency.SelectedIndex; app.ApplySettings();
                }
            };
            switches.Add(Setting(behavior, "主动问候", "回来或闲下来时，听她聊聊季节与所选地点的天气", delegate {return app.State.ProactiveHello;}, delegate {app.State.ProactiveHello=!app.State.ProactiveHello;app.ApplySettings();}));
            switches.Add(Setting(behavior, "随桌回应", "根据输入节奏和指针动静，偶尔做个应景的小动作。只在本机即时判断。", delegate {return app.State.DeskAwareness;}, delegate {app.State.DeskAwareness=!app.State.DeskAwareness;app.ApplySettings();}));
            switches.Add(Setting(behavior, "安静模式", "减少主动冒出的对话气泡", delegate { return app.State.Quiet; }, delegate { app.State.Quiet = !app.State.Quiet; app.ApplySettings(); }));
            switches.Add(Setting(behavior, "减少动态效果", "降低角色动画幅度", delegate { return app.State.ReducedMotion; }, delegate { app.State.ReducedMotion = !app.State.ReducedMotion; app.ApplySettings(); }));
            var reminderRow = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
            var reminderCombo = new ComboBox { MinWidth = 104, Padding = new Thickness(5, 3, 5, 3), FontSize = 13 };
            int[] intervals = { 0, 20, 45, 60 };
            foreach (int minutes in intervals) reminderCombo.Items.Add(minutes == 0 ? "关闭" : "每 " + minutes + " 分钟");
            reminderCombo.SelectionChanged += delegate {
                if (!syncing && reminderCombo.SelectedIndex >= 0)
                    app.SetReminder(intervals[reminderCombo.SelectedIndex]);
            };
            AutomationProperties.SetName(reminderCombo, "休息提醒间隔");
            DockPanel.SetDock(reminderCombo, Dock.Right); reminderRow.Children.Add(reminderCombo);
            reminderRow.Children.Add(Label("休息提醒", 14, Ink)); behavior.Children.Add(reminderRow);
            var connection = new StackPanel();
            var connectionCard = Card(connection);
            connectionCard.Margin = new Thickness(0, 15, 0, 0);
            page.Children.Add(connectionCard);
            var provider = Label("", 12, Muted);
            connection.Children.Add(Section("对话连接", provider));
            var connectionRow = new DockPanel { Margin = new Thickness(0, 11, 0, 0) };
            var configure = Pill("配置连接", app.OpenChatSettings, false);
            DockPanel.SetDock(configure, Dock.Right); connectionRow.Children.Add(configure);
            var details = Label("绑定专用的 ChatGPT 或 Codex 聊天，也可以选择离线陪伴、OpenAI API 或本机 Ollama。", 13, Muted);
            details.TextWrapping = TextWrapping.Wrap; connectionRow.Children.Add(details);
            connection.Children.Add(connectionRow);
            switches.Add(AddReleaseSettings(page));
            updates["settings"] = delegate {
                syncing = true;
                try {
                    scale.Value = app.State.Scale; sizeLabel.Text = Math.Round(app.State.Scale * 100) + "%";
                    provider.Text = app.ChatModeLabel;
                    frequency.SelectedIndex=app.State.RoamFrequency;
                    actionFrequency.SelectedIndex=app.State.ActionFrequency;
                    actionHint.Text=PetState.ActionRateHints[app.State.ActionFrequency];
                    rateHint.Text=PetState.RoamHint(app.State.RoamFrequency);
                    reminderCombo.SelectedIndex = Array.IndexOf(intervals, app.State.ReminderMinutes);
                    foreach (var redraw in switches) redraw();
                } finally { syncing = false; }
            };
            return page;
        }

        private Action Setting(Panel host, string title, string hint, Func<bool> read, Action changed)
        {
            var divider = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 11, 0, 11) };
            divider.BorderBrush=HouseTheme.Brush(Line,false,divider);
            host.Children.Add(divider);
            var row = new DockPanel();
            divider.Child = row;
            var button = ButtonShell(title, false);
            button.Padding = new Thickness(0); button.Width = 46; button.Height = 27;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch; button.VerticalContentAlignment = VerticalAlignment.Stretch;
            button.Background = Brushes.Transparent;
            var track = Frame(null, "#D4CED9", null, 12, new Thickness(3));
            var thumb = new Ellipse { Width = 19, Height = 19, Fill = Brushes.White };
            track.Child = thumb; button.Content = track;
            DockPanel.SetDock(button, Dock.Right); row.Children.Add(button);
            var copy = new StackPanel { Margin = new Thickness(0, 0, 13, 0) };
            row.Children.Add(copy);
            copy.Children.Add(Label(title, 14, Ink));
            var note = Label(hint, 12, Muted); note.TextWrapping = TextWrapping.Wrap; note.Margin = new Thickness(0, 3, 0, 0);
            copy.Children.Add(note);
            Action sync = delegate {
                bool enabled = read();
                track.Background = Brush(enabled ? Accent : "#C7BFCE");
                thumb.HorizontalAlignment = enabled ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                AutomationProperties.SetName(button, title + (enabled ? "，已开启" : "，已关闭"));
            };
            button.Click += delegate { changed(); sync(); };
            sync();
            return sync;
        }

        private static Grid Hero(string first, string last)
        {
            var grid = new Grid { Background = HouseTheme.Gradient(first,last,20), ClipToBounds = true };
            var stars = new Canvas { Width = 250, Height = 231, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            grid.Children.Add(stars);
            for (int i = 0; i < 3; i++) {
                double d = 150 + i * 49;
                var ring = new Ellipse { Width = d, Height = d, Stroke = Brush("#7DFFFFFF"), StrokeThickness = 1 };
                Canvas.SetLeft(ring, 125 - d / 2); Canvas.SetTop(ring, 119 - d / 2); stars.Children.Add(ring);
            }
            foreach (var pos in new[] { new Point(19, 64), new Point(196, 38), new Point(221, 154), new Point(29, 183) }) {
                var star = new Path { Data = Geometry.Parse("M 6,0 Q 6.7,5.3 12,6 Q 6.7,6.7 6,12 Q 5.3,6.7 0,6 Q 5.3,5.3 6,0 Z"), Fill = Brush("#BF9F86B8") };
                Canvas.SetLeft(star, pos.X); Canvas.SetTop(star, pos.Y); stars.Children.Add(star);
            }
            return grid;
        }

        private Image HeroArt(Panel hero, string pose, double size)
        {
            var art = new Image {
                Width = size, Height = size - 9, Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 4, 15, 0), IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
            app.ShowArt(art,pose);
            hero.Children.Add(art);
            return art;
        }

        private static Border FrameHero(Grid hero)
        {
            var border = Frame(hero, null, null, 14, new Thickness(0));
            hero.SizeChanged += delegate { hero.Clip = new RectangleGeometry(new Rect(0, 0, hero.ActualWidth, hero.ActualHeight), 14, 14); };
            return border;
        }

        private static StackPanel Horizontal() { return new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; }
        private static TextBlock Label(string text, double size, string color, bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = TextBrush(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center };
        }

        private static DockPanel Section(string title, string side) { return Section(title, Label(side, 12, Muted)); }
        private static DockPanel Section(string title, TextBlock side)
        {
            var row = new DockPanel();
            DockPanel.SetDock(side, Dock.Right); row.Children.Add(side); row.Children.Add(Label(title, 17, Ink, true));
            return row;
        }

        private static Border Frame(UIElement child, string color, string line, double radius, Thickness pad)
        {
            var frame=new Border {
                Child = child, Background = color == null ? null : Brush(color), CornerRadius = new CornerRadius(radius),
                BorderThickness = new Thickness(line == null ? 0 : 1), Padding = pad
            };
            if(line!=null)frame.BorderBrush=HouseTheme.Brush(line,false,frame);
            return frame;
        }

        private static Border Card(UIElement child) { return Frame(child, "#FFFFFF", Line, 13, new Thickness(18, 15, 18, 16)); }
        private static void Put(Grid grid, UIElement item, int row, int column) { Grid.SetRow(item, row); Grid.SetColumn(item, column); grid.Children.Add(item); }

        private static SolidColorBrush Brush(string value){return HouseTheme.Brush(value);}
        private static SolidColorBrush TextBrush(string value){return HouseTheme.Brush(value,true);}

        private static readonly ControlTemplate Buttons = MakeButtonTemplate();
        private static ControlTemplate MakeButtonTemplate()
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.Name = "surface";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
            border.AppendChild(presenter); template.VisualTree = border;
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, .82, "surface")); template.Triggers.Add(hover);
            var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, .65, "surface")); template.Triggers.Add(pressed);
            return template;
        }

        private static Button ButtonShell(string title, bool primary)
        {
            var button = new Button {
                Content = title, FontSize = 13, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand,
                Foreground = TextBrush(primary ? "#FFFFFF" : Ink), Background = Brush(primary ? Accent : Soft),
                Template = Buttons, Padding = new Thickness(13, 7, 13, 7), HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(button, title);
            return button;
        }
        private static Button Primary(string title, Action click)
        {
            var b = ButtonShell(title, true);
            b.Click += delegate { click(); };
            return b;
        }
        private static Button Pill(string title, Action click, bool primary)
        {
            var b = ButtonShell(title, primary);
            b.MinHeight = 33; b.Margin = new Thickness(0, 2, 5, 2);
            b.Click += delegate { click(); };
            return b;
        }
        private static Button IconButton(string name, string title, Action action)
        {
            var btn = ButtonShell(title, false);
            btn.Background = Brushes.Transparent; btn.Padding = new Thickness(0); btn.Width = 42; btn.Height = 32;
            btn.Content = Glyph(name, Muted, 13); btn.ToolTip = title;
            btn.Click += delegate { action(); };
            return btn;
        }
        private static TextBox Entry(string name, bool multi)
        {
            var box = new TextBox {
                FontSize = 14, Foreground = TextBrush(Ink), Background = Brush("#FBFAFC"),
                BorderThickness = new Thickness(1), Padding = new Thickness(10, 7, 10, 7), AcceptsReturn = multi,
                TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
                VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
                VerticalContentAlignment = multi ? VerticalAlignment.Top : VerticalAlignment.Center, ToolTip = name
            };
            AutomationProperties.SetName(box, name);
            box.BorderBrush=HouseTheme.Brush("#D6CFDF",false,box);
            var template = new ControlTemplate(typeof(TextBox));
            var outline = new FrameworkElementFactory(typeof(Border));
            outline.Name = "outline"; outline.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            outline.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            outline.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            outline.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            var field = new FrameworkElementFactory(typeof(Grid));
            var scroll = new FrameworkElementFactory(typeof(ScrollViewer)); scroll.Name = "PART_ContentHost"; scroll.SetValue(UIElement.FocusableProperty, false);
            field.AppendChild(scroll);
            var prompt = new FrameworkElementFactory(typeof(TextBlock));
            prompt.Name = "placeholder";
            prompt.SetValue(TextBlock.TextProperty, name.StartsWith("自定义") ? "" : name);
            prompt.SetValue(TextBlock.FontSizeProperty, 13.0);
            prompt.SetValue(TextBlock.ForegroundProperty, TextBrush("#847D8F"));
            prompt.SetValue(UIElement.IsHitTestVisibleProperty, false);
            prompt.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 7, 10, 7));
            prompt.SetValue(FrameworkElement.VerticalAlignmentProperty, multi ? VerticalAlignment.Top : VerticalAlignment.Center);
            prompt.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            field.AppendChild(prompt);
            outline.AppendChild(field); template.VisualTree = outline;
            var blank = new Trigger { Property = TextBox.TextProperty, Value = "" };
            blank.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "placeholder")); template.Triggers.Add(blank);
            var focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, HouseTheme.Brush(Accent,true,box), "outline")); template.Triggers.Add(focus);
            box.Template = template;
            return box;
        }
        private static Viewbox Glyph(string name, string color, double size)
        {
            var map = new Dictionary<string,string> {
                {"sticker","M3 5 Q3 3 5 3 H15 Q17 3 17 5 V12 L12 17 H5 Q3 17 3 15 Z M12 17 V14 Q12 12 14 12 H17 M6 7 H7 M10 7 H11 M6 10 Q8 12 10 10"},
                {"echoes","M2 11 C2 8 4 6 7 6 C10 6 12 8 12 11 C12 14 10 16 7 16 C4 16 2 14 2 11 Z M9 4.5 C10 3 11.4 2.5 13 2.5 C15.9 2.5 18 4.7 18 7.5 C18 10 16.7 11.8 14.6 12.5"},
                {"bell", "M4 14 Q6 12 6 8 A4 4 0 0 1 14 8 Q14 12 16 14 Z M8 16 Q10 19 12 16"},
                {"belloff", "M6 10 Q6 12 4 14 H12 M8 4 A4 4 0 0 1 14 8 Q14 10 15 12 M8 16 Q10 19 12 16 M2 2 L18 18"},
                {"music","M7 15 V5 L16 3 V13 M7 15 A2.5 1.8 0 1 1 6.99 14.9 M16 13 A2.5 1.8 0 1 1 15.99 12.9"},
                {"games","M6 6 Q4 6 3 9 L2 14 Q2 17 5 15 L7 13 H13 L15 15 Q18 17 18 14 L17 9 Q16 6 14 6 Z M5 10 H9 M7 8 V12 M13 9 H13.2 M15 11 H15.2"},
                {"sky","M4 14 A3 3 0 0 1 5 8 A5 5 0 0 1 14 9 A3 3 0 1 1 15 15 H5 M14 2 V4 M18 4 L16.5 5.5"},
                {"calendar","M3 4 H17 V17 H3 Z M3 8 H17 M6 2 V6 M14 2 V6 M6 11 H8 M10 11 H12 M6 14 H8"},
                {"home","M2 9 L10 2 L18 9 M4 8 V17 H8 V12 H12 V17 H16 V8"},
                {"timer","M10 4 A7 7 0 1 1 9.99 4 M8 1.5 H12 M10 7 V11 L13 12"},
                {"journal","M3 2 H14 Q17 2 17 5 V17 H5 Q3 17 3 15 Z M6 14 H17 M7 6 H13 M7 9 H12"},
                {"post","M2 4 H18 V16 H2 Z M2 5 L10 11 L18 5 M3 15 L7 10 M17 15 L13 10"},
                {"gallery","M4 2 H16 Q18 2 18 4 V14 Q18 16 16 16 H4 Q2 16 2 14 V4 Q2 2 4 2 Z M5 18 H16 M4 12 L8 8 L12 12 L14 10 L17 13 M13 5 A1 1 0 1 0 13.01 5"},
                {"settings","M2 5 H8 M12 5 H18 M2 10 H12 M16 10 H18 M2 15 H5 M9 15 H18 M8 3 V7 H12 V3 Z M12 8 V12 H16 V8 Z M5 13 V17 H9 V13 Z"},
                {"moon","M14 2 A8 8 0 1 0 18 13 A7.7 7.7 0 0 1 14 2 Z M17 1 L17.5 3 L19.5 3.5 L17.5 4 L17 6 L16.5 4 L14.5 3.5 L16.5 3 Z"},
                {"sun","M10 5.7 A4.3 4.3 0 1 1 9.99 5.7 M10 1 V3 M10 17 V19 M1 10 H3 M17 10 H19 M3.7 3.7 L5.3 5.3 M14.7 14.7 L16.3 16.3 M3.7 16.3 L5.3 14.7 M14.7 5.3 L16.3 3.7"},
                {"tray","M10 2 V12 M6.5 8.5 L10 12 L13.5 8.5 M3 12 V16 H17 V12"},
                {"min","M3 11 H17"}, {"max","M4 4 H16 V16 H4 Z"}, {"close","M4 4 L16 16 M16 4 L4 16"},
                {"next","M7 4 L13 10 L7 16"}
            };
            var canvas = new Canvas { Width = 20, Height = 20 };
            canvas.Children.Add(new Path {
                Data = Geometry.Parse(map[name]), Fill = name == "moon" ? TextBrush(color) : Brushes.Transparent,
                Stroke = TextBrush(color), StrokeThickness = name == "moon" ? .8 : 1.35,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
            });
            return new Viewbox { Width = size, Height = size, Child = canvas, Stretch = Stretch.Uniform };
        }
    }
}
