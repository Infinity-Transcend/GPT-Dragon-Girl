using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    public sealed partial class Companion
    {
        // Isolated window fixture; Start() would also launch the user's system tray and chat polling.
        internal void AttachSceneTestPet(PetWindow window) { pet=window; }
        internal Companion(string profile,int sceneSeed) : this(profile) { rng=new Random(sceneSeed); }
        internal DateTime SceneTestDeadline {get{return nextInterlude;}}
        internal bool SceneTestRoll(PetWindow origin,DateTime now,bool greeting,Func<bool> desktopReady)
        { return TryAmbientScene(origin,now,greeting,desktopReady); }
        internal static bool SceneTestForeground(IntPtr handle) {return WindowAllowsAwareness(handle);}
        internal bool SceneTimerStarted {get{return sceneClock!=null && sceneClock.IsEnabled;}}
    }

    internal sealed partial class PetWindow
    {
        internal ContextMenu SelectSceneFromMenu(ActionScene scene)
        {
            RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Right){
                RoutedEvent=UIElement.MouseRightButtonUpEvent
            });
            var menu=openMenu;
            ItemsControl parent=menu;
            foreach(var label in new[]{"三幕小剧场",scene.Shelf}){
                var branch=parent.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,label));
                var peer=new MenuItemAutomationPeer(branch);
                ((IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse)).Expand();
                parent=branch;
            }
            var leaf=parent.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,scene.Title));
            ((IInvokeProvider)new MenuItemAutomationPeer(leaf).GetPattern(PatternInterface.Invoke)).Invoke();
            return menu;
        }

        internal bool HasStillSceneBeat(ActionScene scene,int index)
        {
            return visiblePose==scene.Art(index) && current.Source==app.Art(visiblePose) &&
                caption.Text==scene.Beats[index].Line && !current.HasAnimatedProperties &&
                !previous.HasAnimatedProperties && !gesture.HasAnimatedProperties;
        }
    }

    internal static partial class Checks
    {
        static void CheckAmbientScenePacing(string profile)
        {
            var app=new Companion(profile,431);
            var pet=new PetWindow(app);
            var echo=new PetWindow(app,new EchoSeat{Id=1});
            app.AttachSceneTestPet(pet);
            try {
                app.State.Energy=23;app.State.Fullness=55;app.State.Roam=false;
                app.State.ProactiveHello=true;app.State.ReducedMotion=app.State.Quiet=app.State.Sleeping=false;
                app.State.FocusEndUtc=0;app.State.PausedSeconds=0;
                var light=Companion.IdleSceneChoices(app.State,null).Select(s=>s.Key).ToArray();
                Expect(new HashSet<string>(light).SetEquals(new[]{"sleeve","pillow","shellphone","paperboat","lullaby"}),
                    "Energy 23 retains five gentle three-act shows");
                var now=app.SceneTestDeadline;
                Func<bool> available=delegate{return true;};
                Func<PetWindow,bool,Func<bool>,bool> draw=(origin,greeting,ready)=>{
                    for(int i=0;i<320;i++)if(app.SceneTestRoll(origin,now,greeting,ready))return true;
                    return false;
                };
                Expect(!draw(echo,false,available) && !draw(echo,true,available),"Echo windows never earn extra ambient-scene rolls");
                app.State.Quiet=true;
                Expect(!draw(pet,false,available) && !draw(pet,true,available),"Quiet mode suppresses both ambient-scene sources");
                app.State.Quiet=false;
                var bounds=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                var popup=new HwndSourceParameters("Ambient scene fullscreen fixture"){
                    WindowStyle=unchecked((int)0x80000000),PositionX=bounds.Left,PositionY=bounds.Top,Width=bounds.Width,Height=bounds.Height};
                using(var fullscreen=new HwndSource(popup)){
                    int desktopChecks=0;
                    Func<bool> ready=()=>{desktopChecks++;return Companion.SceneTestForeground(fullscreen.Handle);};
                    Expect(!draw(pet,false,ready) && !draw(pet,true,ready) && desktopChecks>0,
                        "A monitor-filling native window suppresses both ambient-scene sources");
                }
                var manual=ActionScene.Find("ribbon");
                app.PlayScene(manual);
                Expect(!draw(pet,false,available) && !draw(pet,true,available) && app.CurrentScene==manual,
                    "An explicitly requested show keeps its stage when both idle schedulers are due");
                app.InterruptScene();
                var seen=new HashSet<string>();
                var intervals=new HashSet<int>();
                string last=null;
                for(int i=0;i<64;i++){
                    var started=now;
                    if(!draw(pet,(i%2)==0,available) || !app.SceneTimerStarted || app.SceneStage!=0 ||
                        !pet.DisplaysScenePose || !light.Contains(app.CurrentScene.Key) || app.CurrentScene.Key==last)
                        throw new InvalidOperationException("Ambient show did not schedule an eligible opening beat");
                    last=app.CurrentScene.Key;seen.Add(last);
                    app.InterruptScene();
                    var deadline=app.SceneTestDeadline;
                    var interval=(deadline-started).TotalMinutes;
                    if(interval<30 || interval>38 || interval!=Math.Floor(interval))throw new InvalidOperationException("Ambient cooldown "+interval);
                    intervals.Add((int)interval);
                    now=deadline.AddTicks(-1);
                    if(draw(pet,true,available) || draw(pet,false,available))throw new InvalidOperationException("Independent idle sources bypassed their shared cooldown");
                    now=deadline;
                }
                Expect(seen.Count==5 && intervals.Count==9,
                    "Greeting and heartbeat turns share all 30–38 minute cooldowns and start real scene timers without immediate repeats");
            }
            finally {app.InterruptScene();app.AttachSceneTestPet(null);echo.Close();pet.Close();}
        }

        static void CheckActionScenes(StudioWindow studio, Companion app, string snapshots)
        {
            studio.ShowPage("gallery");
            var root=(FrameworkElement)studio.Content;
            bool reduced=app.State.ReducedMotion, sleep=app.State.Sleeping;
            long focus=app.State.FocusEndUtc;
            int paused=app.State.PausedSeconds;
            string provider=app.State.Provider;
            var companionWindow=new PetWindow(app);
            app.AttachSceneTestPet(companionWindow);
            var stages = new List<int>();
            Action<ActionScene,int> record=delegate(ActionScene scene,int index){stages.Add(index);};
            app.SceneChanged+=record;
            try {
                app.State.ReducedMotion=false;
                app.State.Sleeping=false;
                app.State.FocusEndUtc=0;
                app.State.PausedSeconds=0;
                var digests=new HashSet<string>();
                var voice=new DragonVoice(new Random(312));
                var greetings=new HashSet<string>();
                string pose;
                foreach(int hour in new[]{2,8,12,16,20,23}) for(int n=0;n<6;n++) {
                    string greeting=voice.ClockGreeting(hour,out pose);
                    if(!greetings.Add(greeting) || app.Art(pose)==null) throw new InvalidOperationException("Clock greeting deck or pose");
                }
                foreach(DayOfWeek day in Enum.GetValues(typeof(DayOfWeek))) for(int n=0;n<4;n++) {
                    string greeting=voice.WeekGreeting(day,out pose);
                    if(!greetings.Add(greeting) || app.Art(pose)==null) throw new InvalidOperationException("Calendar greeting deck or pose");
                }
                Expect(greetings.Count==64,"Six dayparts and seven weekdays have complete distinct greeting decks with valid poses");
                Expect(ActionScene.Requested("龙娘，请给我跳支舞吧！").Key=="ribbon" &&
                    ActionScene.Requested("请陪我吹风车。").Key=="pinwheel" && ActionScene.Requested("可以逗我笑吗？").Key=="puppet",
                    "Dance, pinwheel and frog puppet can be requested in ordinary chat");
                foreach(var scene in ActionScene.All) {
                    stages.Clear();
                    if(ActionScene.Requested("龙娘，请"+scene.Title+"吧！")!=scene ||
                        scene.Requests.Any(alias=>ActionScene.Requested(alias)!=scene))
                        throw new InvalidOperationException("Unreachable scene request for "+scene.Key);
                    FindChild<Button>(root,item=>AutomationProperties.GetName(item)==scene.Shelf).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var b=FindChild<Button>(root,item=>AutomationProperties.GetName(item)==scene.Title);
                    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    for(int i=0;i<scene.Beats.Length;i++) {
                        if(app.CurrentScene!=scene || app.SceneStage!=i) throw new InvalidOperationException("Lost scene stage " + i);
                        var frame=app.Art(scene.Art(i));
                        var pixels=Pixels(frame);
                        if(!digests.Add(Digest(pixels))) throw new InvalidOperationException("Repeated scene illustration");
                        int opaque=0, clear=0;
                        for(int j=3;j<pixels.Length;j+=4){if(pixels[j]>230)opaque++;else if(pixels[j]==0)clear++;}
                        if(frame.PixelWidth!=476 || frame.PixelHeight!=512 || opaque<5000 || clear<60000)
                            throw new InvalidOperationException("Invalid transparent scene plate " + scene.Art(i));
                        app.AdvanceScene();
                    }
                    Expect(!app.SceneRunning && string.Join(",",stages)=="0,1,2,-1","Gallery plays all three illustrated scenes in order / "+scene.Title);
                }

                Expect(digests.Count==48 && ActionScene.Shelves.All(s=>ActionScene.All.Count(scene=>scene.Shelf==s)==4),
                    "Sixteen playable shows have 48 distinct illustration plates in four browsable shelves");
                stages.Clear();
                app.Reply("请给我比心吧！");
                if(app.CurrentScene==null || app.CurrentScene.Key!="heart")
                    throw new InvalidOperationException("Natural-language scene request");
                var f=new DispatcherFrame();
                var timeout=new DispatcherTimer {Interval=TimeSpan.FromSeconds(10)};
                timeout.Tick+=delegate{f.Continue=false;};
                Action<ActionScene,int> done=delegate(ActionScene scene,int i){if(i<0)f.Continue=false;};
                app.SceneChanged+=done;timeout.Start();
                try { Dispatcher.PushFrame(f); } finally {timeout.Stop();app.SceneChanged-=done;}
                Expect(!app.SceneRunning && string.Join(",",stages)=="0,1,2,-1","Production dispatcher completes the heart scene automatically from an offline request");
                var shell=ActionScene.Find("shellphone");
                companionWindow.Show();
                stages.Clear();
                var sceneMenu=companionWindow.SelectSceneFromMenu(shell);
                PumpUntil(()=>stages.Contains(-1),"shell phone from context menu",14000);
                Expect(!sceneMenu.IsOpen && string.Join(",",stages)=="0,1,2,-1",
                    "A right-click shell-phone request closes its nested popup and naturally completes every beat");
                companionWindow.Hide();
                using(var client=new HttpClient(new ChatTransport())) {
                    app.State.Provider="ollama";
                    var reply=app.ReplyAsync("请送我花吧！",client).GetAwaiter().GetResult();
                    Expect(reply=="你好呀" && app.SceneRunning && app.CurrentScene.Key=="bouquet" && companionWindow.DisplaysScenePose,
                        "A fast independent model reply leaves the desktop choreography visible while returning its answer");
                    app.State.Provider=provider;
                }
                app.Act("scene-sleeve"); app.InterruptScene(); app.AdvanceScene();
                Expect(!app.SceneRunning,"Interrupted choreography cannot resume a stale beat");
                stages.Clear();
                app.State.ReducedMotion=true;companionWindow.ApplySettings();
                string line=app.PlayScene(shell);
                bool stills=line==shell.Beats[0].Line;
                for(int i=0;i<3;i++){
                    companionWindow.ApplySettings();
                    stills &= app.SceneRunning && app.SceneStage==i && companionWindow.HasStillSceneBeat(shell,i);
                    app.AdvanceScene();
                }
                Expect(stills && !app.SceneRunning && string.Join(",",stages)=="0,1,2,-1",
                    "Reduced motion plays all three still shell-phone illustrations and matching lines across settings refreshes");
                app.State.ReducedMotion=false;app.State.Sleeping=true;
                Expect(app.PlayScene(ActionScene.All[1]).Contains("醒") && !app.SceneRunning,"A sleeping pet stays asleep when a scene is requested");
                app.State.Sleeping=false;app.State.FocusEndUtc=DateTime.UtcNow.AddMinutes(5).Ticks;
                Expect(app.PlayScene(ActionScene.All[1]).Contains("专注") && !app.SceneRunning,"Focus keeps its pose and timer during a scene request");
                app.State.FocusEndUtc=0;
                app.PlayScene(shell);app.Act("sleep");app.AdvanceScene();
                Expect(!app.SceneRunning && app.State.Sleeping,"Putting the pet to bed interrupts a running scene");
                app.Act("wake");app.PlayScene(shell);app.StartFocus(5);app.AdvanceScene();
                Expect(!app.SceneRunning && app.FocusStatus=="running","Starting focus interrupts a running scene");
                app.StopFocus();
                FindChild<Button>(root,item=>AutomationProperties.GetName(item)=="桌角剧场").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var rabbit=FindChild<Button>(root,item=>AutomationProperties.GetName(item)=="帽子里有耳朵");
                rabbit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                app.AdvanceScene();
                Snapshot(studio,"action-theatre",snapshots);
            } finally {
                app.SceneChanged-=record;app.InterruptScene();app.State.ReducedMotion=reduced;
                app.State.Sleeping=sleep;app.State.FocusEndUtc=focus;app.State.PausedSeconds=paused;
                app.State.Provider=provider;app.AttachSceneTestPet(null);companionWindow.Close();
            }
        }
    }
}
