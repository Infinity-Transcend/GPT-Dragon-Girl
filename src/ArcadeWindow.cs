using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed class ArcadeWindow : Window
    {
        enum Stage { Ready, Showing, Echo, ReplayWait, Between, Garden, Paused, Finished }
        static readonly string[] Names={"月白","晨金","海蓝","藤紫","樱粉","枫糖","霜雪","星砂"};
        static readonly string[] Notes={"Do · C5","Re · D5","Mi · E5","Fa · F5","Sol · G5","La · A5","Si · B5","Do · C6"};
        static readonly string[] Hues={"#CEE6D9","#F9D595","#AEDAF2","#D5B8F4","#F4CFD5","#ECC6A6","#D5E4F1","#CCD0F0"};
        readonly Companion app;
        readonly bool bells;
        readonly Random rng=new Random();
        readonly DispatcherTimer metro=new DispatcherTimer();
        readonly UniformGrid cells=new UniformGrid();
        readonly List<Button> pads=new List<Button>();
        readonly List<TextBlock> markers=new List<TextBlock>();
        readonly List<RotateTransform> ringMotion=new List<RotateTransform>();
        readonly List<int> tune=new List<int>();
        readonly TextBlock progress=Copy("",14,"#FBF4E9",true), info=Copy("",13,"#EADFF1"), response=Copy("",15,"#392F46");
        readonly TextBlock companionName=Copy("",12,"#765C85",true);
        readonly Image portrait=new Image{Width=70,Height=77,Stretch=Stretch.Uniform};
        readonly Button go=Btn("",true), pause=Btn("暂停",false), help=Btn("",false);
        readonly ComboBox difficulty=new ComboBox{Width=82,Height=28,VerticalContentAlignment=VerticalAlignment.Center};
        readonly Border darkMask=new Border {Background=Paint("#EC30293C"),Visibility=Visibility.Collapsed};
        readonly List<CanalTile> tiles=new List<CanalTile>();
        Stage stage=Stage.Ready, savedStage;
        CanalBoard board;
        int step, round, attempts, points, tier, cursor;
        bool resting;
        string pose="";

        internal ArcadeWindow(Companion app,bool bells)
        {
            this.app=app; this.bells=bells;
            string name=bells?"风铃回廊":"月露花渠";
            app.NameOn(this, TitleProperty, name+" · {0}");
            app.NameLabel(companionName);
            Width=Math.Min(710,SystemParameters.WorkArea.Width);Height=Math.Min(606,SystemParameters.WorkArea.Height);
            MinWidth=Math.Min(510,SystemParameters.WorkArea.Width);MinHeight=Math.Min(455,SystemParameters.WorkArea.Height);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=Paint("#F7F3F9");
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");UseLayoutRounding=true;
            var root=new DockPanel {Background=Paint("#F7F3F9")};
            InputMethod.SetIsInputMethodEnabled(root,false);
            var header=new Grid {Height=115,ClipToBounds=true};
            header.Children.Add(new Image {Source=app.Art(bells?"arcade-chimes":"arcade-canal"),Stretch=Stretch.UniformToFill});
            header.Children.Add(new Border {Background=new LinearGradientBrush(Color.FromArgb(178,31,23,45),Color.FromArgb(5,28,23,34),0)});
            var headerCopy=new StackPanel {Margin=new Thickness(22,10,16,9),VerticalAlignment=VerticalAlignment.Center};
            headerCopy.Children.Add(Copy(name,25,"#FFF7F4",true));headerCopy.Children.Add(progress);
            info.TextWrapping=TextWrapping.Wrap;headerCopy.Children.Add(info);header.Children.Add(headerCopy);
            DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);

            var foot=new Grid {Margin=new Thickness(17,3,17,9)};
            foot.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});foot.ColumnDefinitions.Add(new ColumnDefinition());
            foot.Children.Add(portrait);
            var chat=new StackPanel {VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(11,2,2,2)};
            response.TextWrapping=TextWrapping.Wrap;chat.Children.Add(companionName);chat.Children.Add(response);Grid.SetColumn(chat,1);foot.Children.Add(chat);
            DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
            var toolbar=new WrapPanel {Margin=new Thickness(18,4,14,0),VerticalAlignment=VerticalAlignment.Center};
            foreach(string s in (bells?new[]{"轻松","合奏","演出"}:new[]{"小庭院","花回廊","月光岛"})) difficulty.Items.Add(s);
            difficulty.SelectedIndex=0;AutomationProperties.SetName(difficulty,"游戏难度");
            difficulty.Margin=new Thickness(0,3,8,3);
            difficulty.SelectionChanged+=delegate { if(stage==Stage.Ready||stage==Stage.Finished) Ready();};
            toolbar.Children.Add(difficulty); toolbar.Children.Add(go);toolbar.Children.Add(help);toolbar.Children.Add(pause);
            DockPanel.SetDock(toolbar,Dock.Bottom);root.Children.Add(toolbar);
            var boardFrame=new Grid { Margin=new Thickness(18,12,18,4),ClipToBounds=true,
                Background=Paint(bells?"#EDE6EF":"#DFEBE5") };
            var scenery=new Image {Source=app.Art(bells?"arcade-chimes":"arcade-canal"),Stretch=Stretch.UniformToFill,Opacity=bells?.11:.12,IsHitTestVisible=false};
            boardFrame.Children.Add(scenery);
            var holder=new Viewbox {Stretch=Stretch.Uniform,StretchDirection=StretchDirection.Both};
            holder.Child=cells;
            if(bells){cells.Width=590;cells.Height=312;cells.Columns=4;cells.Rows=2;}
            else{cells.Width=cells.Height=300;}
            boardFrame.Children.Add(holder);
            darkMask.Child=Copy("已暂停",22,"#FCF6FF",true);((TextBlock)darkMask.Child).TextAlignment=TextAlignment.Center;
            darkMask.Opacity=.97;boardFrame.Children.Add(darkMask);root.Children.Add(boardFrame);Content=root;

            go.Click+=delegate {Command();};pause.Click+=delegate{PauseResume();};help.Click+=delegate{Hint();};
            metro.Tick+=delegate {metro.Stop();Advance();};
            AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler(OnKey),true);
            Loaded+=delegate { if(!bells) FocusCanal(); };
            Deactivated+=delegate {if(CanPause()) PauseResume();};
            Closed+=delegate {metro.Stop();};
            Ready();
        }

        static SolidColorBrush Paint(string hex) { var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b; }
        static TextBlock Copy(string text,double size,string color,bool bold=false)
        {return new TextBlock{ Text=text, FontSize=size, Foreground=Paint(color), FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};}
        static Button Btn(string label,bool main)
        {
            var b=new Button{Content=label,Padding=new Thickness(13,7,13,7),Margin=new Thickness(0,3,6,3),Cursor=Cursors.Hand,
                 Background=Paint(main?"#715783":"#EAE2F0"),Foreground=Paint(main?"#FFFFFF":"#493C53"),FontSize=13,
                 Template=StarGame.RoundedButtonTemplate(),FontWeight=FontWeights.SemiBold};
            AutomationProperties.SetName(b,label);return b;
        }
        static void SetLabel(Button b,string text){b.Content=text;AutomationProperties.SetName(b,text);}
        void Say(string art,string words){if(pose!=art){pose=art;app.ShowArt(portrait,art);}response.Text=words;}
        void Together(string art,string words){Say(art,words);app.CheerAtGame(art,words);}
        void UpdateActions()
        {
            bool ready=stage==Stage.Ready || stage==Stage.Finished;
            difficulty.IsEnabled=ready;
            bool command=ready||stage==Stage.Between;
            go.Visibility=command?Visibility.Visible:Visibility.Collapsed;
            SetLabel(go,stage==Stage.Finished?"再玩一局":stage==Stage.Between?"下一段":bells?"听第一段":"打开水闸");
            help.Visibility=stage==Stage.Echo||stage==Stage.Garden?Visibility.Visible:Visibility.Collapsed;
            SetLabel(help,bells?"再听一遍":"请她指路");
            pause.Visibility=CanPause()||stage==Stage.Paused?Visibility.Visible:Visibility.Collapsed;
            SetLabel(pause,stage==Stage.Paused?"继续":"暂停");
            darkMask.Visibility=stage==Stage.Paused?Visibility.Visible:Visibility.Collapsed;
        }
        bool CanPause(){return stage==Stage.Garden||stage==Stage.Showing||stage==Stage.ReplayWait||stage==Stage.Echo;}
        void Ready()
        {
            stage=Stage.Ready;tier=difficulty.SelectedIndex<0?0:difficulty.SelectedIndex;
            if(bells){
                BellPads();
                progress.Text="跟着铃声复奏  ·  最高 "+app.State.ChimeBest+" 分";
                info.Text="按 1–8 试奏一个八度，也可点风铃。复奏时跟着亮起的编号。";
                Say("bell","先碰碰每只铃听听音色。准备好时，我来敲第一段。");
            } else {
                board=new CanalBoard(3+tier,rng);BuildCanal();
                progress.Text=(3+tier)+" × "+(3+tier)+" 石渠  ·  最高 "+app.State.CanalBest+" 分";
                info.Text="按方向键选格、空格转动即可开局，也可直接点石板。";
                Say("water","我去扶着花枝。把左上角的泉水一路接到右下角那朵花，好吗？");
            }
            UpdateActions();
        }
        void Command()
        {
            if(stage==Stage.Between){round++;AddNote();ShowTune();return;}
            if(stage!=Stage.Ready&&stage!=Stage.Finished)return;
            if(stage==Stage.Finished)Ready();
            points=0;attempts=0;round=1;app.Sound(GameCue.Start);
            if(bells){
                tune.Clear();
                for(int i=0;i<2+tier;i++)AddNote();
                ShowTune();
            }else{
                stage=Stage.Garden;
                Say("flower","水闸打开啦。我会把连上泉眼的水渠染成蓝绿色，你从那里往前找。");
                UpdateCanal();UpdateActions();FocusCanal();
            }
        }
        void AddNote()
        {
            int available=Math.Min(8,3+tier*2+round);
            int v=rng.Next(available);
            if(tune.Count>=2 && tune[tune.Count-1]==v && tune[tune.Count-2]==v) v=(v+1+rng.Next(available-1))%available;
            tune.Add(v);
        }
        void After(double ms){metro.Stop();metro.Interval=TimeSpan.FromMilliseconds(ms);metro.Start();}
        void BellPads()
        {
            cells.Children.Clear();pads.Clear();markers.Clear();ringMotion.Clear();
            for(int i=0;i<Names.Length;i++){
                int index=i;var b=Btn("",false);b.Margin=new Thickness(4);b.Padding=new Thickness(5);
                var card=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                var sway=new RotateTransform();
                var bellArt=new Image { Source=app.Art("windbell-"+i),Width=78,Height=88,Stretch=Stretch.Uniform,
                    RenderTransform=sway,RenderTransformOrigin=new Point(.5,0) };
                RenderOptions.SetBitmapScalingMode(bellArt,BitmapScalingMode.HighQuality);ringMotion.Add(sway);
                card.Children.Add(bellArt);
                var label=Copy(Names[i],18,"#413548",true);label.TextAlignment=TextAlignment.Center;card.Children.Add(label);markers.Add(label);
                var key=Copy((i+1)+"  ·  "+Notes[i],13,"#594B64");key.TextAlignment=TextAlignment.Center;card.Children.Add(key);
                b.Content=card;b.Background=Paint(Hues[i]);AutomationProperties.SetName(b,"风铃 "+(i+1)+" "+Names[i]);
                b.Click+=delegate{Ring(index);};pads.Add(b);cells.Children.Add(b);
            }
        }
        void Light(int which)
        {
            for(int i=0;i<pads.Count;i++){
                pads[i].Background=Paint(i==which?"#FFFDF4":Hues[i]);
                markers[i].Text=(i==which?"✦ ":"")+Names[i];
                if(i==which && !app.State.ReducedMotion) {
                    var sway=new DoubleAnimationUsingKeyFrames {Duration=TimeSpan.FromMilliseconds(360),FillBehavior=FillBehavior.Stop};
                    sway.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromPercent(0)));
                    sway.KeyFrames.Add(new EasingDoubleKeyFrame(6,KeyTime.FromPercent(.2),new SineEase()));
                    sway.KeyFrames.Add(new EasingDoubleKeyFrame(-3,KeyTime.FromPercent(.55),new SineEase()));
                    sway.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromPercent(1),new SineEase()));
                    ringMotion[i].BeginAnimation(RotateTransform.AngleProperty,sway);
                }
                AutomationProperties.SetName(pads[i],"风铃 "+(i+1)+" "+Names[i]+(i==which?" 正在响":""));
            }
        }
        void ShowTune()
        {
            step=0;resting=false;stage=Stage.Showing;Light(-1);UpdateActions();
            progress.Text="第 "+round+" / 5 段   ·   "+tune.Count+" 个音   ·   "+points+" 分";
            info.Text="听"+app.PetName+"示范……";
            Say("bell",round==1?"看我的手，亮起来的铃就是这一拍。轮到你时，我把拍子放慢。":"我把刚才的旋律留着，又在末尾添了一声。");
            After(560);
        }
        internal void Advance()
        {
            if(stage==Stage.ReplayWait){ShowTune();return;}
            if(stage==Stage.Echo){Light(-1);return;}
            if(stage!=Stage.Showing)return;
            if(resting){Light(-1);resting=false;After(185-tier*25);return;}
            if(step>=tune.Count){
                stage=Stage.Echo;step=0;Light(-1);
                info.Text="轮到你  ·  0 / "+tune.Count;
                Say("wave","该你啦，我把铃绳递过来。想再听一次，随时招呼我。");UpdateActions();return;
            }
            int note=tune[step++];
            Light(note);app.Sound(GameCue.Note,note);resting=true;
            info.Text="第 "+step+" 拍   ·   "+Names[note]+"  "+(note+1);After(525-tier*85);
        }
        void Ring(int index)
        {
            if(stage==Stage.Ready){app.Sound(GameCue.Note,index);Light(index);Say("bell",Names[index]+"这只铃是"+Notes[index]+"音。你想从哪一只开始试？");return;}
            if(stage!=Stage.Echo)return;
            metro.Stop();Light(index);app.Sound(GameCue.Note,index);
            if(tune[step]!=index){
                stage=Stage.ReplayWait;attempts++;
                Together("shy","刚才第 "+(step+1)+" 拍晃过去啦。我再轻轻敲一遍，你接着试。");
                info.Text="再听一次示范";UpdateActions();After(1050);return;
            }
            step++;info.Text="轮到你  ·  "+step+" / "+tune.Count;
            if(step<tune.Count){Say("happy",app.GameAside("chimeBeat",step%2==1?"嗯，就是这个音。我轻轻点头给你打拍子。":"我们合上啦。余下的几声慢慢来。"));After(270);return;}
            points+=Math.Max(12,(18+4*tier)*tune.Count-4*attempts);attempts=0;Light(-1);
            if(round==5){Finish();return;}
            app.Sound(GameCue.Combo,round);stage=Stage.Between;
            progress.Text="第 "+round+" 段完成   ·   "+points+" 分";
            info.Text="准备好再听下一段。";
            Together("cheer",app.GameAside("chimePhrase",round%2==0?"刚才那几声一前一后，像两只鸟在回信。最后一封是你寄的。":"合得真整齐！我差点开心得把自己尾巴上的小铃也摇响了。"));UpdateActions();
        }
        void BuildCanal()
        {
            cells.Children.Clear();pads.Clear();tiles.Clear();cells.Columns=cells.Rows=board.Size;cursor=0;
            for(int i=0;i<board.Ports.Length;i++){
                int index=i;var tile=new CanalTile();var pad=Btn("",false);
                pad.Margin=new Thickness(.6);pad.Padding=new Thickness(0);
                pad.HorizontalContentAlignment=HorizontalAlignment.Stretch;pad.VerticalContentAlignment=VerticalAlignment.Stretch;
                pad.Template=CanalTemplate(); pad.Content=tile;
                pad.GotKeyboardFocus+=delegate{SelectCanal(index);};
                pad.Click+=delegate{SelectCanal(index);if(stage==Stage.Ready)Command();Turn(index);};pads.Add(pad);tiles.Add(tile);cells.Children.Add(pad);
            }
            SelectCanal(0);PaintCanal();
        }
        void SelectCanal(int index)
        {
            cursor=index;
            for(int i=0;i<tiles.Count;i++)tiles[i].Select(i==cursor);
        }
        void FocusCanal()
        {
            if(pads.Count==0)return;
            SelectCanal(cursor);
            if(IsVisible)pads[cursor].Focus();
        }
        static ControlTemplate CanalTemplate()
        {
            // Stretch the drawing into the tile, keeping a visible native focus ring.
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Stretch);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Stretch);
            var edge=new FrameworkElementFactory(typeof(Border));edge.Name="rim";edge.SetValue(Border.BorderThicknessProperty,new Thickness(2));
            edge.SetValue(Border.BorderBrushProperty,Brushes.Transparent);edge.AppendChild(content);
            var template=new ControlTemplate(typeof(Button)){VisualTree=edge};
            var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};
            focus.Setters.Add(new Setter(Border.BorderBrushProperty,Paint("#9C6F42"),"rim"));template.Triggers.Add(focus);
            return template;
        }
        void PaintCanal()
        {
            for(int i=0;i<tiles.Count;i++) {
                tiles[i].Set(board.Ports[i],board.Wet[i],i==0,i==tiles.Count-1,board.Complete&&i==tiles.Count-1);
                AutomationProperties.SetName(pads[i],"石渠 "+(i/board.Size+1)+" 行 "+(i%board.Size+1)+" 列 "+CanalTile.PortsDescription(board.Ports[i])+
                    (i==0?" 泉眼":i==tiles.Count-1?" 花圃":"")+(board.Wet[i]?" 已通水":""));
            }
        }
        void UpdateCanal()
        {
            PaintCanal();progress.Text=board.Wet.Count(v=>v)+" 格通水   ·   转动 "+board.Turns+" 次";
            info.Text="方向键选格，空格转动，Esc 暂停。让水从左上泉眼流到右下花圃。";
        }
        void Turn(int index)
        {
            if(stage!=Stage.Garden)return;
            int before=board.Wet.Count(v=>v);board.Rotate(index);UpdateCanal();
            int after=board.Wet.Count(v=>v);
            app.Sound(after>before?GameCue.Water:GameCue.Turn,after%6);
            if(board.Complete){Finish();return;}
            if(after>before)Together("water",app.GameAside("canalFlow",after>before+1?"一下子接通了好几格！听，水声已经走在我们前头了。":
                after==1?"第一股泉水进来啦。你转石板，我替你看看弯道。":
                board.Turns%2==0?"又多了一段水光。你看，花苞都朝我们这边偏了一点。":"水把苔藓都打湿了。我沿着你开的路去接下一滴。"));
            else if(after<before)Say("think","刚才那股水停在上一个转角。没关系，再转一圈就能试别的路。");
            else if(board.Turns%3==0)Say("flower","我守着花圃，你从蓝绿色的水头往前找。时间够，我们慢慢转。");
        }
        void Hint()
        {
            if(stage==Stage.Echo){attempts++;ShowTune();return;}
            if(stage!=Stage.Garden)return;
            int hint=board.Hint();UpdateCanal();app.Sound(GameCue.Hint);
            if(board.Complete){Finish();return;}
            if(hint>=0){cursor=hint;FocusCanal();Say("map","这块我来转好。我们一起看看第 "+(hint/board.Size+1)+" 行，第 "+(hint%board.Size+1)+" 列的下一段。");}
        }
        void Finish()
        {
            stage=Stage.Finished;metro.Stop();if(!bells)points=board.Score;
            app.RecordArcade(bells,points);app.Sound(GameCue.Finish);
            progress.Text=(bells?"合奏完成":"花圃通水")+"   ·   "+points+" 分";
            info.Text=bells?"五段旋律已经合奏完毕。":"一共转动 "+board.Turns+" 次，请她指路 "+board.Hints+" 次。";
            Together(bells?"violin":"flower",app.GameAside(bells?"chimeEnd":"canalEnd",bells?"最后一个音落下的时候，我特意停了一拍。想多听一会儿你的余音。":"开花啦！这一朵是我们一起浇开的。我画进手帐，把你的名字写在旁边。"));
            UpdateActions();
        }
        void PauseResume()
        {
            if(stage==Stage.Paused){
                stage=savedStage;
                if(stage==Stage.Garden){UpdateCanal();Say("water","泉水等着呢。我们从刚才的地方接着来。");UpdateActions();FocusCanal();}
                else ShowTune();
                return;
            }
            if(!CanPause())return;
            savedStage=stage;stage=Stage.Paused;metro.Stop();
            if(bells)Light(-1);
            Say("tea","我替你把这里记好。等你回来，轻轻点一下继续。");
            info.Text="已暂停，进度保留。";UpdateActions();
        }
        void OnKey(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.Escape && (stage==Stage.Paused||CanPause())){e.Handled=true;if(!e.IsRepeat)PauseResume();return;}
            if(difficulty.IsKeyboardFocusWithin && difficulty.IsDropDownOpen)return;
            if(bells && (stage==Stage.Echo||stage==Stage.Ready)){
                int n=(int)e.Key-(int)Key.D1;
                if(n<0||n>=Names.Length)n=(int)e.Key-(int)Key.NumPad1;
                if(n>=0&&n<Names.Length && Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;if(!e.IsRepeat)Ring(n);}
                return;
            }
            if(bells || Keyboard.Modifiers!=ModifierKeys.None)return;
            var key=e.Key==Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            bool arrow=key==Key.Left||key==Key.Right||key==Key.Up||key==Key.Down;
            if(!arrow && key!=Key.Space && !(key==Key.Enter && cells.IsKeyboardFocusWithin))return;
            if(stage!=Stage.Garden && stage!=Stage.Ready && stage!=Stage.Paused)return;
            e.Handled=true;
            if(stage==Stage.Paused){if(e.IsRepeat)return;PauseResume();}
            else if(stage==Stage.Ready)Command();
            if(!arrow){FocusCanal();if(!e.IsRepeat)Turn(cursor);return;}
            int row=cursor/board.Size,col=cursor%board.Size;
            if(key==Key.Left)col=Math.Max(0,col-1);
            if(key==Key.Right)col=Math.Min(board.Size-1,col+1);
            if(key==Key.Up)row=Math.Max(0,row-1);
            if(key==Key.Down)row=Math.Min(board.Size-1,row+1);
            cursor=row*board.Size+col;FocusCanal();
        }
        sealed class CanalTile : FrameworkElement
        {
            static readonly Brush stone=Paint("#E6DECF"),waterStone=Paint("#CCE0D9"),rim=Paint("#A8A593"),dry=Paint("#B4AD9C"),wet=Paint("#4B9E9A"),
                gloss=Paint("#A8E6DF"),gold=Paint("#F0BC75"),leaf=Paint("#669572"),selection=Paint("#8A5A29");
            int ports;bool wetTile,spring,end,flower,selected;
            internal void Select(bool value){if(selected!=value){selected=value;InvalidateVisual();}}
            internal void Set(int p,bool w,bool first,bool last,bool bloom){ports=p;wetTile=w;spring=first;end=last;flower=bloom;InvalidateVisual();}
            internal static string PortsDescription(int p) {
                string str="";
                if((p&1)!=0)str+="上";if((p&2)!=0)str+="右";if((p&4)!=0)str+="下";if((p&8)!=0)str+="左";
                return str;
            }
            protected override void OnRender(DrawingContext dc)
            {
                double w=ActualWidth,h=ActualHeight,m=Math.Min(w,h),r=m*.12;
                dc.DrawRoundedRectangle(wetTile?waterStone:stone,new Pen(rim,1),new Rect(.5,.5,Math.Max(0,w-1),Math.Max(0,h-1)),r,r);
                var mid=new Point(w*.5,h*.5);
                var side=new[]{new Point(w*.5,0),new Point(w,h*.5),new Point(w*.5,h),new Point(0,h*.5)};
                var bed=new Pen(wetTile?wet:dry,m*.235){StartLineCap=PenLineCap.Round};
                for(int d=0;d<4;d++)if((ports & (1<<d))!=0)dc.DrawLine(bed,mid,side[d]);
                if(wetTile){
                    var shine=new Pen(gloss,m*.047);
                    for(int d=0;d<4;d++)if((ports & (1<<d))!=0)dc.DrawLine(shine,mid,side[d]);
                }
                if(spring)dc.DrawEllipse(gloss,new Pen(wet,1.2),new Point(w*.15,h*.5),m*.078,m*.078);
                if(end) {
                    Point bud=new Point(w*.79,h*.27);
                    for(int i=0;i<5;i++){double a=i*2*Math.PI/5;dc.DrawEllipse(flower?gold:leaf,null,new Point(bud.X+Math.Cos(a)*m*.071,bud.Y+Math.Sin(a)*m*.071),m*.052,m*.052);}
                    dc.DrawEllipse(gold,null,bud,m*.03,m*.03);
                }
                if(selected && m>5)dc.DrawRoundedRectangle(null,new Pen(selection,2.4),
                    new Rect(2,2,w-4,h-4),r,r);
            }
        }
    }
}
