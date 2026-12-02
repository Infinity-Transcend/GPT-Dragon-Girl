using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed partial class PetWindow : Window
    {
        private const double DesignWidth = 248;
        private const double DesignHeight = 316;
        private readonly Companion app;
        private readonly Canvas stage = new Canvas();
        private readonly Grid puppet = new Grid();
        private readonly Grid atRest = new Grid();
        private readonly Grid steps = new Grid { Opacity = 0, IsHitTestVisible = false };
        private readonly Image walkingSprite = new Image();
        private Task<BitmapSource[]> preparingWalk;
        private Stroll preparedStyle, nextStyle, previousStroll;
        internal Stroll WalkingStyle { get; private set; }
        private bool waitingForWalk,waitingForManualWalk,previousRoam;
        private int previousFrequency=-1;
        private BitmapSource[] walkFrames;
        private int activityVersion;
        private readonly Image current = new Image();
        private readonly Image previous = new Image();
        private readonly ScaleTransform facing = new ScaleTransform(1, 1);
        private readonly ScaleTransform breath = new ScaleTransform(1, 1);
        private readonly RotateTransform lean = new RotateTransform();
        private readonly TranslateTransform floatOffset = new TranslateTransform();
        private readonly TranslateTransform gesture = new TranslateTransform();
        private readonly RotateTransform expressionLean = new RotateTransform();
        private readonly ScaleTransform expressionScale = new ScaleTransform(1, 1);
        private readonly TranslateTransform gaitOffset = new TranslateTransform();
        private readonly Border balloon = new Border();
        private readonly TextBlock caption = new TextBlock();
        private readonly Canvas particles = new Canvas { IsHitTestVisible = false };
        private readonly DispatcherTimer heartbeat = new DispatcherTimer();
        private readonly DispatcherTimer pendingClick = new DispatcherTimer();
        private readonly DispatcherTimer poseTimer = new DispatcherTimer();
        private readonly DispatcherTimer speechTimer = new DispatcherTimer();
        private readonly Random random;
        private readonly System.Diagnostics.Stopwatch walkingClock = new System.Diagnostics.Stopwatch();
        private DateTime nextWalk, nextGesture;
        private int previousActionFrequency = -1;
        private DateTime lastInput = DateTime.UtcNow;
        internal bool CanOfferHello {get {return !walking && !waitingForManualWalk && !pressed && !menuOpen && !IsMouseOver &&
            !poseTimer.IsEnabled && balloon.Visibility!=Visibility.Visible && (DateTime.UtcNow-lastInput).TotalSeconds>15;}}
        private NativePoint pressedAt;
        private NativePoint dragPointer;
        private int releasedDragVersion=-1;
        private bool pendingDragDpi;
        private NativeRect pressedWindow;
        private int startX, targetX, walkY, previousWindowX, stepIndex;
        private double walkCycles, pixelsPerUnit;
        private bool walking, manualWalk;
        private IntPtr hwnd;
        private bool pressed, dragged, menuOpen, initialized, repositionPending;
        private int placementVersion;
        private string basePose = "idle";
        private string visiblePose;
        private bool? motionEnabled;
        private double appliedScale;
        private ContextMenu openMenu;

        public PetWindow(Companion app) : this(app,null) { }
        internal PetWindow(Companion app,EchoSeat seat)
        {
            this.app = app;
            echoSeat=seat;
            random=new Random(Guid.NewGuid().GetHashCode());
            app.NameOn(this, TitleProperty, seat==null ? "{0} · 桌面伙伴" : "{0}分身 · "+Companion.EchoName(seat.Id));
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.Manual;
            stage.Width = DesignWidth;
            stage.Height = DesignHeight;
            RenderOptions.SetBitmapScalingMode(puppet, BitmapScalingMode.HighQuality);
            puppet.Width = 222;
            puppet.Height = 221;
            atRest.RenderTransformOrigin = new Point(0.5, 0.96);
            TransformGroup transforms = new TransformGroup();
            transforms.Children.Add(breath);
            transforms.Children.Add(lean);
            transforms.Children.Add(floatOffset);
            transforms.Children.Add(expressionScale);
            transforms.Children.Add(expressionLean);
            transforms.Children.Add(gesture);
            transforms.Children.Add(carryTilt);
            transforms.Children.Add(carryLag);
            atRest.RenderTransform = transforms;
            puppet.RenderTransform = gaitOffset;
            current.Stretch = previous.Stretch = Stretch.Uniform;
            current.VerticalAlignment = previous.VerticalAlignment = VerticalAlignment.Bottom;
            current.Cursor = Cursors.Hand;
            previous.IsHitTestVisible = false;
            previous.Opacity = 0;
            atRest.Children.Add(previous);
            atRest.Children.Add(current);
            steps.RenderTransformOrigin = new Point(.5, .96);
            steps.RenderTransform = facing;
            steps.Children.Add(walkingSprite);
            puppet.Children.Add(atRest);
            puppet.Children.Add(steps);
            Place(puppet, 13, 86);
            particles.Width = DesignWidth;
            particles.Height = DesignHeight;
            Place(particles, 0, 0);

            balloon.Background = Solid("#FFFDFB");
            balloon.BorderBrush = Solid("#C7BBD7");
            balloon.BorderThickness = new Thickness(1);
            balloon.CornerRadius = new CornerRadius(15, 15, 15, 4);
            balloon.Padding = new Thickness(13, 8, 13, 9);
            balloon.MaxWidth = 229;
            balloon.IsHitTestVisible = false;
            balloon.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) { e.Handled = true; };
            balloon.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                e.Handled = true;
                balloon.Visibility = Visibility.Collapsed;
                app.OpenPanel("journal");
            };
            caption.FontFamily = new FontFamily("Microsoft YaHei UI");
            caption.FontSize = 12;
            caption.Foreground = Solid("#403951");
            caption.LineHeight = 19;
            caption.TextWrapping = TextWrapping.Wrap;
            balloon.Child = caption;
            balloon.Visibility = Visibility.Collapsed;
            stage.Children.Add(balloon);
            Canvas.SetLeft(balloon, 10);
            Canvas.SetBottom(balloon, 228);
            Content = new Viewbox { Stretch = Stretch.Uniform, Child = stage };

            pendingClick.Tick += delegate {
                pendingClick.Stop();
                if (!menuOpen && IsVisible) FinishTapRun(); else tapRun.Finish();
            };
            poseTimer.Tick += delegate { poseTimer.Stop(); ResetGesture(); DisplayPose(basePose); };
            speechTimer.Tick += delegate { speechTimer.Stop(); balloon.Visibility = Visibility.Collapsed; };
            heartbeat.Interval = TimeSpan.FromSeconds(2);
            heartbeat.Tick += delegate { ConsiderActivity(); };
            pastimeBeat.Tick += FinishPastime;
            AttachPointerInput();
            MouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                CancelTapRun(); Touch(); ShowMenu(); e.Handled = true;
            };
            IsVisibleChanged += delegate {
                if (!IsVisible) InterruptOwnScene();
                if (initialized) StartActivity();
            };
            SourceInitialized += delegate {
                hwnd = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(HandleMessage);
                ApplyNativeStyle();
            };
            Loaded += delegate {
                initialized = true;
                RestorePosition();
                StartActivity();
            };
            Closed += delegate {
                pastimeBeat.Stop();
                EndDrape();
                InterruptOwnScene();
                initialized = false;
                heartbeat.Stop();
                CancelTapRun();
                poseTimer.Stop();
                speechTimer.Stop();
                EndWalk();
                EndFlight(false);
                if (openMenu != null) openMenu.IsOpen = false;
            };
            DisplayPose("idle");
            ApplySettings();
        }

        private static SolidColorBrush Solid(string hex)
        {
            SolidColorBrush brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }

        private void Place(UIElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            stage.Children.Add(element);
        }

        public void ApplySettings()
        {
            Topmost = app.State.AlwaysOnTop;
            double scale = app.State.Scale;
            if (double.IsNaN(scale) || double.IsInfinity(scale)) scale = 1;
            scale = Math.Max(.5, Math.Min(2.5, scale));
            bool resized = Math.Abs(appliedScale - scale) > .001;
            if (resized)
            {
                NativeRect before = new NativeRect();
                bool anchored = initialized && GetWindowRect(hwnd, out before);
                Width = DesignWidth * scale;
                Height = DesignHeight * scale;
                appliedScale = scale;
                int version = ++placementVersion;
                if (anchored)
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate {
                        if (version != placementVersion || !initialized) return;
                        NativeRect after;
                        if (GetWindowRect(hwnd, out after))
                            PlaceWindow(before.Right - after.Width, before.Bottom - after.Height, true);
                    }));
            }
            ApplyNativeStyle();
            if(previousActionFrequency!=app.State.ActionFrequency) {
                previousActionFrequency=app.State.ActionFrequency; ScheduleGesture();
            }
            if(previousFrequency!=app.State.RoamFrequency || previousRoam!=app.State.Roam) {
                previousFrequency=app.State.RoamFrequency; previousRoam=app.State.Roam; ScheduleWalk();
            }
            if (app.State.Quiet) balloon.Visibility = Visibility.Collapsed;
            if ((!app.State.Roam && !manualWalk) || app.State.ReducedMotion || resized) EndWalk();
            if ((!app.State.Roam && !manualFlight) || app.State.ReducedMotion || resized) EndFlight(false);
            if (app.State.ReducedMotion) {
                previous.BeginAnimation(OpacityProperty, null);
                current.BeginAnimation(OpacityProperty, null);
                ResetGesture();
            }
            UpdateMotion(false);
        }

        private void StartActivity()
        {
            if (IsVisible)
            {
                ScheduleWalk();
                ScheduleGesture();
                heartbeat.Start();
            }
            else
            {
                heartbeat.Stop(); CancelTapRun(); EndWalk(); EndFlight(false);
            }
            UpdateMotion(true);
        }

        private void UpdateMotion(bool force)
        {
            bool enabled = IsVisible && !app.State.ReducedMotion;
            if (!force && motionEnabled == enabled) return;
            motionEnabled = enabled;
            bool sleeping = visiblePose == "sleep";
            double period = sleeping ? 4.8 : app.State.MatureForm ? 4.25 : 3.4;
            Loop(breath, ScaleTransform.ScaleYProperty, 1, app.State.MatureForm ? 1.006 : sleeping ? 1.016 : 1.012, period, enabled);
            Loop(breath, ScaleTransform.ScaleXProperty, 1, .997, period, enabled);
            Loop(lean, RotateTransform.AngleProperty, -.35, .35, 4.6, enabled && !sleeping);
            Loop(floatOffset, TranslateTransform.YProperty, 0, app.State.MatureForm ? -.65 : -1.8, period, enabled && !sleeping);
            if (!enabled)
            {
                EndDrape();
                ResetGesture();
                particles.Children.Clear();
            }
        }

        private static void Loop(Animatable target, DependencyProperty property, double from, double to, double period, bool enabled)
        {
            if (!enabled) { target.BeginAnimation(property, null); return; }
            DoubleAnimation anim = new DoubleAnimation(from, to, TimeSpan.FromSeconds(period / 2));
            anim.AutoReverse = true;
            anim.RepeatBehavior = RepeatBehavior.Forever;
            anim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            Timeline.SetDesiredFrameRate(anim, 25);
            target.BeginAnimation(property, anim);
        }

        public void SetBasePose(string key)
        {
            InterruptOwnScene();
            basePose = string.IsNullOrEmpty(key) ? "idle" : key;
            poseTimer.Stop();
            EndWalk();
            EndFlight(false);
            DisplayPose(basePose);
        }

        internal void SayJournalReminder(string message)
        {
            Say(message, "letter");
            if (balloon.Visibility != Visibility.Visible || app.State.PassThrough) return;
            balloon.ToolTip = "点这里翻开随身手帐";
            balloon.Cursor = Cursors.Hand;
            balloon.IsHitTestVisible = true;
        }

        public void Say(string message, string pose)
        {
            balloon.IsHitTestVisible = false;
            balloon.ToolTip = null;
            balloon.Cursor = null;
            Touch();
            poseTimer.Stop();
            if (!string.IsNullOrEmpty(pose))
            {
                if (pose == "sleep" || pose == "focus" || pose == "idle") basePose = pose;
                DisplayPose(app.State.ReducedMotion && Pastime.Has(pose) ? pose+"-end" : pose);
                if (pose != basePose)
                {
                    poseTimer.Interval = TimeSpan.FromSeconds(5);
                    poseTimer.Start();
                }
                if (!app.State.ReducedMotion && IsVisible) PlayGesture(pose);
            }
            ShowSpeech(message);
        }

        private void ShowSpeech(string message)
        {
            speechTimer.Stop();
            if (app.State.Quiet || string.IsNullOrWhiteSpace(message)) { balloon.Visibility = Visibility.Collapsed; return; }
            caption.Text = message;
            caption.LineHeight = message.Length > 41 ? 16.5 : 19;
            caption.MaxHeight = message.Length > 41 ? 66 : 60;
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            balloon.Visibility = Visibility.Visible;
            speechTimer.Interval = TimeSpan.FromSeconds(Math.Min(12, Math.Max(4.5, message.Length * .18)));
            speechTimer.Start();
        }

        internal void FinishScenePose()
        {
            if (!DisplaysScenePose) return;
            poseTimer.Stop(); speechTimer.Stop();
            balloon.Visibility = Visibility.Collapsed;
            ResetGesture(); DisplayPose(basePose);
        }

        internal bool DisplaysScenePose { get { return visiblePose != null && visiblePose.StartsWith("scene-",StringComparison.Ordinal); } }

        private void DisplayPose(string pose, bool crossfade = true)
        {
            if (pose == visiblePose) return;
            if(app.State.MatureForm && pose==DragPosture.Land && HorizontalCarry(visiblePose)){
                if(drapeAttached && !app.State.ReducedMotion){settlingCarry=true;visiblePose=pose;return;}
                pose=basePose;
            }
            pastimeBeat.Stop(); pendingPastime=null;
            if(app.State.MatureForm && (settlingCarry || HorizontalCarry(visiblePose)) && HorizontalCarry(pose)){
                settlingCarry=false;visiblePose=pose;return;
            }
            settlingCarry=false;
            BitmapSource art=app.Art(pose) ?? app.Art("idle");
            if(art==null)return;
            bool sleepChanged = (visiblePose == "sleep") != (pose == "sleep");
            var outgoing = crossfade ? DragOutgoingPortrait(pose) : null;
            ChangeDrapeLayers(pose, outgoing != null && outgoing != current.Source);
            previous.BeginAnimation(OpacityProperty, null);
            current.BeginAnimation(OpacityProperty, null);
            previous.Source = outgoing;
            current.Source = art;
            if (previous.Source != null && IsVisible && !app.State.ReducedMotion)
            {
                TimeSpan duration = TimeSpan.FromMilliseconds(170);
                var fadeOut = new DoubleAnimation(1, 0, duration);
                var fadeIn = new DoubleAnimation(0, 1, duration);
                if (pose.StartsWith("drag-", StringComparison.Ordinal))
                {
                    // Overlap the registered faces through a change of grip so
                    // the shared silhouette keeps its visual weight.
                    fadeOut.EasingFunction = new SineEase { EasingMode = EasingMode.EaseIn };
                    fadeIn.EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut };
                }
                previous.BeginAnimation(OpacityProperty, fadeOut);
                current.BeginAnimation(OpacityProperty, fadeIn);
            }
            visiblePose = pose;
            UpdateMotion(sleepChanged);
        }

        private void ResetGesture()
        {
            gesture.BeginAnimation(TranslateTransform.XProperty, null);
            gesture.BeginAnimation(TranslateTransform.YProperty, null);
            expressionLean.BeginAnimation(RotateTransform.AngleProperty, null);
            expressionScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        }

        // Land at rest on the last key. Short accents follow the illustrated action
        // instead of rotating every pose with the same repeating motion.
        private static void Accent(Animatable target, DependencyProperty property, double seconds, params double[] values)
        {
            var motion = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(seconds), FillBehavior = FillBehavior.Stop };
            for (int i = 0; i < values.Length; i++)
            {
                var time = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(seconds * i / (values.Length - 1)));
                motion.KeyFrames.Add(new EasingDoubleKeyFrame(values[i], time, new SineEase { EasingMode = EasingMode.EaseInOut }));
            }
            target.BeginAnimation(property, motion);
        }

        private void PlayGesture(string pose)
        {
            ResetGesture();
            if(PlayPastime(pose) || PlayWeatherGesture(pose)) return;
            switch (pose)
            {
                case "scene-sleeve-0":
                case "scene-pinwheel-2":
                    Accent(gesture, TranslateTransform.XProperty, 1.7, 0,-2,-4,-3,0); break;
                case "scene-pinwheel-0":
                case "scene-puppet-0":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.8, 0,1.1,1.8,0); break;
                case "scene-pinwheel-1":
                    Accent(expressionScale, ScaleTransform.ScaleXProperty, 2.2, 1,1.008,.994,1); break;
                case "scene-ribbon-0":
                case "scene-puppet-2":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2, 1,.985,.99,1); break;
                case "scene-ribbon-1":
                    Accent(gesture, TranslateTransform.XProperty, 2.3, 0,-2.3,3.2,1,0);
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.3, 0,-1.4,1.5,0); break;
                case "scene-ribbon-2":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.1, 0,1.8,1.2,0); break;
                case "scene-puppet-1":
                    Accent(gesture, TranslateTransform.YProperty, 2.3, 0,-1.7,0,-1.2,0); break;
                case "scene-sleeve-1":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.2, 0,-1.2,-2.6,-1,-1.8,0); break;
                case "scene-sleeve-2":
                case "scene-bouquet-2":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 1.8, 1,.985,.995,1); break;
                case "scene-bouquet-0":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.9, 0,1.5,-.8,0); break;
                case "scene-bouquet-1":
                    Accent(gesture, TranslateTransform.XProperty, 2, 0,2.3,1,-1.3,0); break;
                case "scene-heart-0":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.7, 0,2.1,1,0); break;
                case "scene-heart-1":
                    Accent(gesture, TranslateTransform.YProperty, 1.6, 0,-2.7,-1.6,0); break;
                case "scene-heart-2": Sparkle(true); break;
                case "scene-pillow-0":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 1.6, 1,.987,1); break;
                case "scene-pillow-1":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.9, 0,-2.6,-1.4,0); break;
                case "scene-pillow-2":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2.5, 1,1.009,1); break;
                case "wave":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.3, 0, -2.1, 1.8, -1, 0);
                    break;
                case "stretch":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2.1, 1, .989, 1.028, 1.023, 1);
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.1, 0, -1.7, -3, -1, 0);
                    break;
                case "tea":
                case "snack":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.9, 0, 1.1, 2.1, .9, 0);
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 1.9, 1, .991, .994, .99, 1);
                    break;
                case "curtsy":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 1.6, 1, .976, .96, .986, 1);
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.6, 0, 1.8, 3.8, 1.5, 0);
                    break;
                case "yawn":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2.7, 1, 1.016, 1.022, .987, 1);
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.7, 0, -1.5, -2.3, 1.3, 0);
                    break;
                case "write":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2, 0, 1.6, .5, 1.4, .4, 1, 0);
                    break;
                case "lantern":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.8, 0, -1.4, .7, -.3, 0);
                    Scatter("·✧", "#E0BC75", "#FFC885", 4, false);
                    break;
                case "telescope":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.9, 0, -1.9, -1.5, 1.1, 0);
                    break;
                case "violin":
                    Accent(expressionLean, RotateTransform.AngleProperty, 3.3, 0, -1.7, 1.2, -1.5, .7, 0);
                    Scatter("♪♫", "#9978B0", "#AF829F", 4, false);
                    break;
                case "flower":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2.4, 1, .993, .988, 1.007, 1);
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.4, 0, 1.4, 2.6, .8, 0);
                    break;
                case "origami":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.3, 0, 1.4, .3, 1.2, 0);
                    break;
                case "rain":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.7, 0, -.9, 1.3, 0);
                    Scatter("⋮", "#8BADD1", "#A3BCCF", 5, true);
                    break;
                case "bake":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 1.8, 1, .985, 1.007, 1);
                    break;
                case "letter":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.7, 0, 1.3, 1.8, -.4, 0);
                    break;
                case "sketch":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.5, 0, 1.1, .4, 1.6, .5, 0);
                    break;
                case "map":
                    Accent(expressionLean, RotateTransform.AngleProperty, 3, 0, -1.8, -1.1, 1, 0);
                    break;
                case "scarf":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2, 1, .992, .984, .995, 1);
                    Accent(gesture, TranslateTransform.XProperty, 2, 0, 1.5, 2, .8, 0);
                    break;
                case "bell":
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.35, 0, -2.2, 1.2, -1.1, .5, 0);
                    Scatter("♪", "#AE8AC5", "#BD9C65", 3, false);
                    break;
                case "water":
                    Accent(expressionLean, RotateTransform.AngleProperty, 2.4, 0, -1.2, -2.5, -1.4, 0);
                    break;
                case "picnic":
                    Accent(expressionScale, ScaleTransform.ScaleYProperty, 2.3, 1, 1.009, 1.013, 1.006, 1);
                    break;
                case "peek":
                    Accent(gesture, TranslateTransform.XProperty, 1.5, 0, -3, -7, -4, 0);
                    Accent(expressionLean, RotateTransform.AngleProperty, 1.5, 0, -1.6, -3.6, -2, 0);
                    break;
                case "cheer":
                    Accent(gesture, TranslateTransform.YProperty, .95, 0, -7, 0, -4, 0);
                    Sparkle(false); break;
                case "star":
                    Accent(gesture, TranslateTransform.YProperty, 1.8, 0, -2, -4, -1.5, 0);
                    Sparkle(false); break;
                case "happy":
                case "shy":
                    Accent(gesture, TranslateTransform.YProperty, .5, 0, pose == "happy" ? -4 : -2, 0);
                    Sparkle(pose == "shy"); break;
            }
        }

        private void Sparkle(bool shy)
        {
            Scatter(shy ? "♡✦" : "✦", "#B893D4", "#D19F72", 5, false);
        }

        private void Scatter(string marks, string first, string second, int count, bool falling)
        {
            particles.Children.Clear();
            for (int i = 0; i < count; i++)
            {
                TextBlock star = new TextBlock {
                    Text = marks[i % marks.Length].ToString(),
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    FontSize = 10 + random.Next(8),
                    Foreground = Solid(i % 2 == 0 ? first : second)
                };
                double side = i % 2 == 0 ? -1 : 1;
                Canvas.SetLeft(star, 118 + side * (47 + random.Next(25)));
                Canvas.SetTop(star, (falling ? 82 : 129) + random.Next(54));
                TranslateTransform offset = new TranslateTransform();
                star.RenderTransform = offset;
                particles.Children.Add(star);
                TimeSpan duration = TimeSpan.FromMilliseconds(700 + 90 * i);
                offset.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, side * (8 + i), duration));
                offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, falling ? 25 + 3 * i : -20 - 2 * i, duration));
                DoubleAnimation fade = new DoubleAnimation(.95, 0, duration);
                fade.Completed += delegate { particles.Children.Remove(star); };
                star.BeginAnimation(OpacityProperty, fade);
            }
        }

        private void Touch() { if(duetPose!=null)FinishDuet(activityVersion);InterruptOwnScene(); activityVersion++; lastInput = DateTime.UtcNow; EndWalk(); EndFlight(false); ScheduleWalk(); ScheduleGesture(); }
        private void ScheduleWalk() { nextWalk = DateTime.UtcNow.AddSeconds(app.State.NextRoamDelay(random)); }
        private Stroll UpcomingStroll()
        {
            if(nextStyle==null) {
                var candidates=Array.FindAll(Stroll.All,s=>s!=previousStroll);
                nextStyle=candidates[random.Next(candidates.Length)];
            }
            return nextStyle;
        }
        private void ScheduleGesture() { nextGesture = app.State.ActionFrequency==0 ? DateTime.MaxValue : DateTime.UtcNow.AddSeconds(PetState.IdleSeconds(app.State.ActionFrequency,random)); }

        private void Press(object sender, MouseButtonEventArgs e)
        {
            if (app.State.PassThrough || menuOpen) return;
            NativePoint at;
            if(!PointerPosition(e,out at) || !GetWindowRect(hwnd,out pressedWindow))return;
            if(tapRun.Active && (Math.Abs(at.X-lastRelease.X)>Math.Max(4,GetSystemMetrics(36)) ||
                Math.Abs(at.Y-lastRelease.Y)>Math.Max(4,GetSystemMetrics(37))))FinishTapRun();
            pendingClick.Stop();
            Touch();
            pressedAt=at;dragged=false;pressed=true;
            // Capture tracks motion outside our bounds. A release inside the pet
            // still counts on desktops where Windows declines mouse capture.
            CaptureMouse();
            e.Handled = true;
        }

        private void AttachPointerInput()
        {
            MouseLeftButtonDown += Press;
            MouseMove += Move;
            MouseLeftButtonUp += Release;
            LostMouseCapture += PointerCaptureLost;
            MouseLeave += PointerLeft;
        }
        private void PointerCaptureLost(object sender,MouseEventArgs e){CancelHeldPointer();}
        private void PointerLeft(object sender,MouseEventArgs e){if(pressed && !IsMouseCaptured)CancelHeldPointer();}

        private void Move(object sender, MouseEventArgs e)
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
            NativePoint mouse;
            if (!PointerPosition(e,out mouse)) return;
            MoveHeldPointer(mouse);
        }
        private void MoveHeldPointer(NativePoint mouse)
        {
            if (!pressed) return;
            int dx = mouse.X - pressedAt.X, dy = mouse.Y - pressedAt.Y;
            if (!dragged && Math.Abs(dx) + Math.Abs(dy) < 6) return;
            if(!dragged){CancelTapRun();dragged=true;StartDragFeedback(mouse);}
            else MoveDrape(mouse);
            PositionUnderPointer(mouse);
        }
        // Physical size can double between the button-down monitor and the current
        // one. Keep the grabbed fraction of the body under the same physical cursor.
        private static NativeRect DragPlacement(NativeRect origin,NativePoint grab,NativePoint mouse,NativeRect current,NativeRect work)
        {
            double fx=(grab.X-origin.Left)/(double)Math.Max(1,origin.Width);
            double fy=(grab.Y-origin.Top)/(double)Math.Max(1,origin.Height);
            return ClampToWork(current.At(mouse.X-(int)Math.Round(fx*current.Width),
                mouse.Y-(int)Math.Round(fy*current.Height)),work);
        }
        private void PositionUnderPointer(NativePoint mouse)
        {
            dragPointer=mouse;
            NativeRect current;
            if(!GetWindowRect(hwnd,out current))return;
            var area=WorkArea(MonitorFromPoint(mouse,2));
            var target=DragPlacement(pressedWindow,pressedAt,mouse,current,area);
            if(current.Left!=target.Left || current.Top!=target.Top)
                SetWindowPos(hwnd,IntPtr.Zero,target.Left,target.Top,0,0,MoveFlags);
        }
        private void FinishDragPlacement()
        {
            releasedDragVersion=activityVersion;
            droppedAt=DateTime.UtcNow;
            PositionUnderPointer(dragPointer);
            RememberPosition();FinishDragFeedback();
        }

        private void Release(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            pressed = false;
            ReleaseMouseCapture();
            if (dragged) {
                NativePoint last;
                if(PointerPosition(e,out last))dragPointer=last;
                FinishDragPlacement();
            }
            else
            {
                QueueTapRelease();
            }
            e.Handled = true;
        }

        private void ShowMenu()
        {
            if (menuOpen || app.State.PassThrough) return;
            ContextMenu menu = new ContextMenu {
                FontFamily = new FontFamily("Microsoft YaHei UI"),
                FontSize = 13, MinWidth = 172,
                Foreground = Solid("#403951"), Background = Solid("#FFFCFF"),
                BorderBrush = Solid("#CCBFD8"), BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                Placement = PlacementMode.MousePoint, PlacementTarget = this
            };
            if(echoSeat!=null){OpenEchoMenu(menu);return;}
            AddCommand(menu, "陪伴手帐", "✧", app.OpenHouse);
            var echoMenu = new MenuItem { Header = "分身", Padding = new Thickness(6, 4, 14, 4) };
            var summon = new MenuItem { Header = "召唤分身", IsEnabled = app.EchoCount < Companion.MaxEchoes };
            summon.Click += delegate { app.AddEcho(); };
            var courtyard = new MenuItem { Header = "打开分身小庭" };
            courtyard.Click += delegate { app.OpenPanel("echoes"); };
            echoMenu.Items.Add(summon);
            echoMenu.Items.Add(courtyard);
            menu.Items.Add(echoMenu);
            AddCommand(menu, app.SwitchFormLabel, "✧", delegate {
                AfterMenuClick(menu, delegate { app.SetForm(!app.MatureForm); });
            });
            menu.Items.Add(new Separator());
            AddCommand(menu, "摸摸头", "♡", delegate { app.Act("pet"); });
            AddCommand(menu, "喂点心", "♧", delegate { app.Act("feed"); });
            AddCommand(menu, "一起玩", "♫", delegate { app.OpenPanel("games"); });
            AddCommand(menu, "唱片室", "♪", delegate { app.OpenPanel("music"); });
            AddCommand(menu, "聊天表情册", "✉", delegate { app.OpenPanel("stickers"); });
            bool sleeping = basePose == "sleep";
            AddCommand(menu, sleeping ? "叫醒她" : "小睡片刻", "☾", delegate { app.Act(sleeping ? "wake" : "sleep"); });
            var takeWalk = AddCommand(menu, "立即散步", "♧", delegate {
                AfterMenuClick(menu, delegate { WalkNow(); });
            });
            takeWalk.IsEnabled = CanWalk();
            AddMatureWalkMenu(menu);
            var takeFlight = AddCommand(menu, "展翅飞行", "✧", delegate {
                AfterMenuClick(menu, delegate { FlyNow(); });
            });
            takeFlight.IsEnabled = CanWalk();
            var bankFlight=AddCommand(menu,"乘风回旋","✧",delegate {
                AfterMenuClick(menu, delegate { FlyNow(FlightStyle.Bank); });
            });
            bankFlight.IsEnabled=takeFlight.IsEnabled;
            if (!takeWalk.IsEnabled)
            {
                string reason = app.State.ReducedMotion ? "关闭「减少动态效果」即可散步或飞行" : "小憩或专注结束后可以散步和飞行";
                foreach (var movement in new[] { takeWalk, takeFlight, bankFlight }) {
                    movement.ToolTip = reason;
                    ToolTipService.SetShowOnDisabled(movement, true);
                }
            }
            var actions = new MenuItem { Header = "动作手册", Padding = new Thickness(6, 4, 14, 4) };
            AddGesture(actions, "探头张望", "peek"); AddGesture(actions, "伸个懒腰", "stretch");
            AddGesture(actions, "喝下午茶", "tea"); AddGesture(actions, "寻找星星", "star");
            AddGesture(actions, "提裙行礼", "curtsy"); AddGesture(actions, "打个哈欠", "yawn");
            AddGesture(actions, "为你加油", "cheer"); AddGesture(actions, "埋头写字", "write");
            var crafts = new MenuItem { Header = "她的小爱好", Padding = new Thickness(6, 4, 14, 4) };
            AddGesture(crafts, "提灯寻路", "lantern"); AddGesture(crafts, "镜中寻星", "telescope");
            AddGesture(crafts, "拉小提琴", "violin"); AddGesture(crafts, "低头闻花", "flower");
            AddGesture(crafts, "折一只鹤", "origami"); AddGesture(crafts, "撑开雨伞", "rain");
            AddGesture(crafts, "烘星饼干", "bake"); AddGesture(crafts, "展信细读", "letter");
            var outings = new MenuItem { Header = "旅途与日常", Padding = new Thickness(6, 4, 14, 4) };
            AddGesture(outings, "沿途写生", "sketch"); AddGesture(outings, "递上围巾", "scarf");
            AddGesture(outings, "轻摇铜铃", "bell"); AddGesture(outings, "展开地图", "map");
            AddGesture(outings, "给花浇水", "water"); AddGesture(outings, "草地野餐", "picnic");
            menu.Items.Add(actions);
            menu.Items.Add(crafts);
            menu.Items.Add(outings);
            var seasons = new MenuItem { Header = "四时日常", Padding = new Thickness(6,4,14,4) };
            foreach (var group in DailyAction.Shelves) {
                var submenu=new MenuItem {Header=group.Name};
                foreach(var item in group.Actions) AddGesture(submenu,item.Title,item.Key);
                seasons.Items.Add(submenu);
            }
            menu.Items.Add(seasons);
            var scenes = new MenuItem { Header = "三幕小剧场", Padding = new Thickness(6, 4, 14, 4) };
            foreach (var shelf in ActionScene.Shelves) {
                var group=new MenuItem {Header=shelf};
                foreach(var item in ActionScene.ForForm(app.State.MatureForm)) {
                    if(item.Shelf!=shelf) continue;
                    var scene=item;
                    var choice=new MenuItem {Header=scene.Title};
                    choice.Click+=delegate {
                        AfterMenuClick(menu, delegate {app.PlayScene(scene);});
                    };
                    group.Items.Add(choice);
                }
                scenes.Items.Add(group);
            }
            menu.Items.Add(scenes);
            menu.Items.Add(new Separator());
            AddCommand(menu, "专注时钟", "◷", delegate { app.OpenPanel("focus"); });
            AddCommand(menu, "手帐记录", "✎", delegate { app.OpenPanel("journal"); });
            AddCommand(menu, "日历与闹钟", "◷", delegate { app.OpenPanel("planner"); });
            AddCommand(menu, "窗边天气", "☁", delegate { app.OpenPanel("weather"); });
            AddCommand(menu, "旅行手记", "✉", delegate { app.OpenPanel("travel"); });
            AddCommand(menu, "桌宠设置", "⚙", delegate { app.OpenPanel("settings"); });
            menu.Items.Add(new Separator());
            AddCommand(menu, "鼠标穿透", "◇", delegate { app.TogglePassThrough(); });
            AddCommand(menu, "退出桌宠", "×", app.Quit);
            menuOpen = true;
            openMenu = menu;
            menu.Closed += delegate {
                menuOpen = false;
                openMenu = null;
                lastInput = DateTime.UtcNow;
                ScheduleWalk();
                ScheduleGesture();
            };
            menu.IsOpen = true;
        }

        // A WPF popup can still be closing when its menu item invokes the command.
        // Wait for this particular popup, including its closing animation.
        private void AfterMenuClick(ContextMenu menu, Action command)
        {
            if (openMenu != menu) {
                if (IsVisible) command();
                return;
            }
            RoutedEventHandler closed = null;
            closed = delegate {
                menu.Closed -= closed;
                if (IsVisible) command();
            };
            menu.Closed += closed;
            menu.IsOpen = false;
        }

        private void AddGesture(MenuItem group, string label, string pose)
        {
            var item = new MenuItem { Header = label };
            item.Click += delegate { app.Act("gesture-" + pose); };
            group.Items.Add(item);
        }

        private static MenuItem AddCommand(ContextMenu menu, string label, string icon, Action command)
        {
            MenuItem item = new MenuItem { Header = label, Padding = new Thickness(6, 4, 14, 4) };
            item.Icon = new TextBlock {
                Text = icon, FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 15,
                Foreground = Solid("#806697"), TextAlignment = TextAlignment.Center
            };
            item.Click += delegate { command(); };
            menu.Items.Add(item);
            return item;
        }

        private bool CanWalk()
        {
            return initialized && IsVisible && !app.State.ReducedMotion && basePose == "idle" && !pressed && !walking && !Flying;
        }

        private void ConsiderActivity()
        {
            if (app.SceneRunning) return;
            if (!CanWalk() || menuOpen || IsMouseOver || balloon.IsVisible || poseTimer.IsEnabled ||
                (DateTime.UtcNow - lastInput).TotalSeconds < 15) return;
            if(waitingForWalk) return;
            if (app.State.Roam && DateTime.UtcNow >= nextWalk.AddSeconds(-5)) WarmWalk(UpcomingStroll());
            if (app.State.Roam && DateTime.UtcNow >= nextWalk)
            {
                if (random.Next(3) == 0) BeginFlight(false); else BeginWalk(false,UpcomingStroll());
                return;
            }
            if (!app.IdleActionsAllowed || DateTime.UtcNow < nextGesture) return;
            if (app.TryAmbientScene(this, DateTime.UtcNow, false)) return;
            string pose = app.DrawIdleAction();
            DisplayPose(pose);
            PlayGesture(pose);
            poseTimer.Interval = TimeSpan.FromSeconds(pose == "tea" || pose == "write" ? 5 : 3.5);
            poseTimer.Start();
            ScheduleGesture();
        }

        public void WalkNow(Stroll style=null,Vector? direction=null)
        {
            EndFlight(false);
            if (!IsVisible) Show();
            if (app.State.ReducedMotion) { Say("现在开着减少动态效果。我在这里陪你。", basePose); return; }
            if (basePose == "sleep") { Say("等我睡醒，再一起散散步……", "sleep"); return; }
            if (basePose == "focus") { Say("这页还没读完呢，专注结束再一起走走。", "focus"); return; }
            EndWalk();
            BeginWalk(true,style ?? Stroll.Plain,direction);
        }

        internal void WarmWalk(Stroll style=null)
        {
            style=style ?? Stroll.Plain;
            if (app.State.ReducedMotion || app.State.MatureForm || preparedStyle==style) return;
            preparedStyle=style;
            preparingWalk=app.WalkFramesFor(style);
        }

        private async void BeginWalk(bool manual,Stroll style=null,Vector? direction=null)
        {
            if (!CanWalk() || menuOpen || (!manual && !app.State.Roam)) return;
            style=style ?? Stroll.Plain;
            requestedStroll=style; requestedWalkDirection=direction;
            int version=++activityVersion;
            waitingForWalk=true;
            waitingForManualWalk=manual;
            try {
                // A model command or a startup caller can arrive on the owning
                // STA before WPF has installed its dispatcher context. Resume
                // this bake on that dispatcher before touching any visuals.
                if(!(System.Threading.SynchronizationContext.Current is DispatcherSynchronizationContext)){
                    await Dispatcher.Yield(DispatcherPriority.Normal);
                    if(version!=activityVersion || !CanWalk())return;
                }
                BitmapSource[] frames;
                if(app.State.MatureForm){
                    frames=await app.MatureSteps(style);
                }else{
                    WarmWalk(style);
                    frames=await preparingWalk;
                }
                if(version!=activityVersion || !CanWalk() || menuOpen || (!manual && !app.State.Roam)) return;
                walkFrames=frames;
            } catch(TaskCanceledException) {return;}
            finally {if(version==activityVersion){waitingForWalk=false;waitingForManualWalk=false;}}
            WalkingStyle=style;
            previousStroll=style; nextStyle=null;
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            NativeRect area = WorkArea(MonitorFromWindow(hwnd, 2));
            pixelsPerUnit = rect.Width / DesignWidth;
            startX = rect.Left;
            walkY = rect.Top;
            ScheduleWalk();
            int dir;
            if(app.State.MatureForm){
                var bounds=new Rect(area.Left,area.Top,Math.Max(0,area.Width-rect.Width),Math.Max(0,area.Height-rect.Height));
                var start=new Point(rect.Left,rect.Top);
                var route=MatureWalkRoute.Plan(bounds,start,MatureGait.StrideFor(style)*puppet.Height/512*pixelsPerUnit,random,direction);
                if(route==null){
                    if(manual) Say("这边已经到桌沿了。我们换个方向，慢慢走吧。",basePose);
                    return;
                }
                targetX=(int)Math.Round(route.Finish.X);
                walkCycles=route.Cycles;dir=route.Heading.X<0 ? -1 : 1;
            }else{
                double stride = style.Stride * puppet.Height / walkFrames[0].PixelHeight * pixelsPerUnit;
                if(stride<=0)return;
                int preferredSteps = random.Next(6, 12);
                double distance = preferredSteps * stride * .5;
                int minX = area.Left, maxX = Math.Max(minX, area.Right - rect.Width);
                dir = random.Next(2) == 0 ? -1 : 1;
                if ((dir < 0 && rect.Left - minX < distance) || (dir > 0 && maxX - rect.Left < distance))
                    dir = rect.Left - minX > maxX - rect.Left ? -1 : 1;
                int room = dir > 0 ? maxX - startX : startX - minX;
                int stepsThatFit = Math.Min(preferredSteps, (int)Math.Floor(2 * room / stride));
                if (stepsThatFit < 1) return;
                walkCycles = stepsThatFit * .5;
                targetX = startX + dir * (int)Math.Round(walkCycles * stride);
            }
            poseTimer.Stop(); speechTimer.Stop(); balloon.Visibility = Visibility.Collapsed;
            walking = true; manualWalk = manual; stepIndex = -1; previousWindowX = startX;
            WalkDirection=new Vector(dir,0);
            particles.Children.Clear();
            facing.ScaleX = dir;
            ShowStep(0);
            LayerOpacity(atRest, 0, true);
            LayerOpacity(steps, 1, true);
            walkingClock.Restart();
            StartMotionFrames(OnWalkRender);
        }

        private void OnWalkRender()
        {
            if (!walking) return;
            if (!IsVisible || (!manualWalk && (!app.State.Roam || IsMouseOver)) || app.State.ReducedMotion)
            { EndWalk(); return; }
            double period=app.State.MatureForm ? MatureGait.PeriodFor(WalkingStyle) : WalkingStyle.Period;
            double cycle = WalkCycle.PhaseAt(walkingClock.Elapsed.TotalSeconds, walkCycles,period);
            double exact = startX + (targetX - startX) * (cycle / walkCycles);
            int x = (int)Math.Round(exact);
            if (x != previousWindowX)
            {
                SetWindowPos(hwnd, IntPtr.Zero, x, walkY, 0, 0, MoveFlags);
                previousWindowX = x;
            }
            ShowStep(cycle);
            gaitOffset.X = (exact - x) / pixelsPerUnit;
            if (cycle >= walkCycles) EndWalk();
        }

        MatureGaze walkGaze;
        private void ShowStep(double cycle)
        {
            int index = (int)Math.Round((cycle-Math.Floor(cycle))*walkFrames.Length)%walkFrames.Length;
            if(stepIndex < 0)
                walkGaze = app.State.MatureForm ? new MatureGaze(app.Art(MatureWalkRoute.Plate(WalkingStyle)), WalkingStyle, random) : null;
            var frame = walkGaze == null ? walkFrames[index] : walkGaze.Frame(walkFrames[index], index,
                stepIndex < 0 ? 0 : walkingClock.Elapsed.TotalSeconds);
            stepIndex = index;
            if(walkingSprite.Source != frame) walkingSprite.Source = frame;
            if(echoSeat==null)app.ShowWalkFrame(frame, cycle, walkCycles, facing.ScaleX > 0);
        }

        private static void LayerOpacity(UIElement layer, double value, bool animate)
        {
            double from = layer.Opacity;
            layer.BeginAnimation(OpacityProperty, null);
            layer.Opacity = value;
            if (!animate || Math.Abs(from - value) < .001) return;
            var transition = new DoubleAnimation(from, value, TimeSpan.FromMilliseconds(180)) {
                FillBehavior = FillBehavior.Stop, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            layer.BeginAnimation(OpacityProperty, transition);
        }

        private void EndWalk()
        {
            if(waitingForWalk) {++activityVersion;waitingForWalk=false;waitingForManualWalk=false;}
            if (!walking) return;
            walking = false; manualWalk = false;
            StopMotionFrames(OnWalkRender);
            walkingClock.Reset();
            gaitOffset.X = gaitOffset.Y = 0;
            bool animate = initialized && IsVisible && !app.State.ReducedMotion;
            ResetGesture();
            DisplayPose(basePose, false);
            LayerOpacity(atRest, 1, animate);
            LayerOpacity(steps, 0, animate);
            ScheduleGesture();
        }

        private void RestorePosition()
        {
            if(echoSeat!=null && !echoSeat.Placed){app.PlaceNewEcho(this);return;}
            double x = app.State.Left, y = app.State.Top;
            if(echoSeat!=null){x=echoSeat.Left;y=echoSeat.Top;}
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y) ||
                Math.Abs(x) > 1000000 || Math.Abs(y) > 1000000)
                ResetPosition();
            else PlaceWindow((int)Math.Round(x), (int)Math.Round(y), false);
        }

        public void ResetPosition()
        {
            if (hwnd == IntPtr.Zero) return;
            ++placementVersion;
            EndWalk();
            EndFlight(false);
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            NativeRect area = WorkArea(MonitorFromPoint(new NativePoint(), 1));
            MoveClamped(rect.At(area.Right - rect.Width - 25, area.Bottom - rect.Height - 12), area);
            RememberPosition();
        }

        private void RememberPosition()
        {
            if(echoSeat!=null){StoreEchoPosition();app.Save();return;}
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            app.State.Left = rect.Left; app.State.Top = rect.Top;
            app.Save();
        }

        private void PlaceWindow(int x, int y, bool updateState)
        {
            NativeRect rect;
            if (!GetWindowRect(hwnd, out rect)) return;
            rect = rect.At(x, y);
            MoveClamped(rect, WorkArea(MonitorFromRect(ref rect, 2)));
            if (updateState) RememberPosition();
        }

        private const uint MoveFlags = 0x0001 | 0x0004 | 0x0010 | 0x0200;

        private static NativeRect ClampToWork(NativeRect rect, NativeRect area)
        {
            int x = Math.Max(area.Left, Math.Min(rect.Left, area.Right - rect.Width));
            int y = Math.Max(area.Top, Math.Min(rect.Top, area.Bottom - rect.Height));
            return rect.At(x,y);
        }
        private void MoveClamped(NativeRect rect, NativeRect area)
        {
            var target=ClampToWork(rect,area);
            SetWindowPos(hwnd, IntPtr.Zero, target.Left, target.Top, 0, 0, MoveFlags);
        }

        private static NativeRect WorkArea(IntPtr monitor)
        {
            MonitorInfo info = new MonitorInfo();
            info.Size = Marshal.SizeOf(typeof(MonitorInfo));
            if (GetMonitorInfo(monitor, ref info)) return info.Work;
            return new NativeRect { Right = GetSystemMetrics(0), Bottom = GetSystemMetrics(1) };
        }

        private void ApplyNativeStyle()
        {
            if (hwnd == IntPtr.Zero) return;
            int style = GetWindowLong(hwnd, -20) | 0x80;
            style = app.State.PassThrough ? (style | 0x20) : (style & ~0x20);
            if (GetWindowLong(hwnd, -20) != style) SetWindowLong(hwnd, -20, style);
        }

        private IntPtr HandleMessage(IntPtr window, int message, IntPtr wp, IntPtr lp, ref bool handled)
        {
            if (message == 0x21) { handled = true; return new IntPtr(3); } // MA_NOACTIVATE
            if(message==0x02E0 && ((pressed && dragged) || (RecentlyDropped && activityVersion==releasedDragVersion)))
                pendingDragDpi=true;
            if ((message == 0x007E || message == 0x001A || message == 0x02E0) && initialized && !repositionPending)
            {
                EndWalk();
                EndFlight(false);
                repositionPending = true;
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate {
                    repositionPending = false;
                    bool correctedDrag=pendingDragDpi;
                    pendingDragDpi=false;
                    // WPF applies the DPI-suggested size after the hook returns.
                    // A quick release may already have saved the earlier dimensions.
                    if(initialized && correctedDrag && ((pressed && dragged) || (!pressed && activityVersion==releasedDragVersion && RecentlyDropped))){
                        PositionUnderPointer(dragPointer);
                        if(!pressed)RememberPosition();
                        return;
                    }
                    NativeRect rect;
                    if (initialized && GetWindowRect(hwnd, out rect)) PlaceWindow(rect.Left, rect.Top, false);
                }));
            }
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
            public NativeRect At(int x, int y) { return new NativeRect { Left = x, Top = y, Right = x + Width, Bottom = y + Height }; }
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] private static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    }
}
