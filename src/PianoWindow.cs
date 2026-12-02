using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lunaria
{
    internal sealed class PianoWindow : Window
    {
        static readonly Key[] Keys={Key.A,Key.S,Key.D,Key.F,Key.G,Key.H,Key.J,Key.K,Key.Z,Key.L,Key.W,Key.E,Key.T,Key.Y,Key.U,Key.O};
        static readonly string[] Pitch={"C4","D4","E4","F4","G4","A4","B4","C5","B3","D5","C♯4","D♯4","F♯4","G♯4","A♯4","C♯5"};
        const int WhiteCount=10;
        const string ScoreNotes="123456789abcdefg";
        // Four grid units per white key. Accidentals sit on the seams between them.
        static readonly int[] KeyColumns={4,8,12,16,20,24,28,32,0,36,7,11,19,23,27,35};
        static readonly string[] Titles={"自由弹奏","小星星","欢乐颂","月窗问候","雨后的转角"};
        static readonly string[][] Phrases={
            new string[0],
            new[]{"1155665","4433221","5544332","5544332","1155665","4433221"},
            new[]{"33455432","1123322","33455432","1123211"},
            new[]{"135853","246542","3568753","425321"},
            new[]{"9135","2d6ga","a7f6","5c21"}
        };
        readonly Companion app;
        readonly PianoAudio audio;
        readonly Button[] keys=new Button[Keys.Length];
        readonly int[] sources=new int[Keys.Length];
        readonly DispatcherTimer[] pulses=new DispatcherTimer[Keys.Length];
        readonly ComboBox pieces=new ComboBox();
        readonly TextBlock score,caption,voice,tone;
        readonly Image face=new Image {Width=62,Height=67,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,12,0)};
        readonly Button restart;
        int song, phrase, beat, played;
        bool finished,closed,pedal;
        DateTime nextAside;
        internal PianoWindow(Companion app)
        {
            this.app=app;audio=new PianoAudio(app.State);
            app.NameOn(this, TitleProperty, "月窗电子琴 · {0}");Width=Math.Min(778,SystemParameters.WorkArea.Width);Height=Math.Min(557,SystemParameters.WorkArea.Height);
            MinWidth=Math.Min(480,SystemParameters.WorkArea.Width);MinHeight=Math.Min(420,SystemParameters.WorkArea.Height);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");UseLayoutRounding=true;
            var root=new DockPanel {Background=Ink("#F6F2F4")};Content=root;InputMethod.SetIsInputMethodEnabled(root,false);
            var header=new Grid{Height=105,ClipToBounds=true};
            header.Children.Add(new Image{Source=app.Art("journey-musicbox"),Stretch=Stretch.UniformToFill});
            header.Children.Add(new Border{Background=new LinearGradientBrush(Color.FromArgb(227,40,28,45),Color.FromArgb(35,40,28,45),0)});
            var intro=new StackPanel{Margin=new Thickness(24,0,18,0),VerticalAlignment=VerticalAlignment.Center};
            intro.Children.Add(Text("月窗电子琴",27,"#FFF7E8",true));
            intro.Children.Add(Text("按字母弹琴，可同时按下组成和弦。按住空格踩下延音踏板，松开收音。",14,"#F1E4EB",false));
            header.Children.Add(intro);DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);

            var footer=new DockPanel{Margin=new Thickness(20,6,18,6)};
            DockPanel.SetDock(face,Dock.Left);footer.Children.Add(face);
            var quote=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            quote.Children.Add(app.NameLabel(Text("",12,"#866185",true)));voice=Text("",14,"#4C3D50",false);voice.TextWrapping=TextWrapping.Wrap;
            quote.Children.Add(voice);footer.Children.Add(quote);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);

            var toolbar=new DockPanel{Margin=new Thickness(20,13,20,8)};
            pieces.Width=121;pieces.Height=30;pieces.ItemsSource=Titles;
            AutomationProperties.SetName(pieces,"选择弹奏曲目");DockPanel.SetDock(pieces,Dock.Left);toolbar.Children.Add(pieces);
            restart=new Button{Content="从头弹",Margin=new Thickness(9,0,0,0),Padding=new Thickness(10,2,10,2),Focusable=true};
            AutomationProperties.SetName(restart,"从头弹");
            DockPanel.SetDock(restart,Dock.Right);toolbar.Children.Add(restart);
            tone=Text("B3 – D5",13,"#775E7B",true);tone.HorizontalAlignment=HorizontalAlignment.Right;toolbar.Children.Add(tone);
            DockPanel.SetDock(toolbar,Dock.Top);root.Children.Add(toolbar);

            var console=new Grid{Margin=new Thickness(18,0,18,0),Background=new LinearGradientBrush(Color.FromRgb(55,44,64),Color.FromRgb(76,57,67),90)};
            console.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});console.RowDefinitions.Add(new RowDefinition());
            var notation=new StackPanel{Margin=new Thickness(15,7,12,7)};
            caption=Text("",13,"#E4C6B8",true);score=Text("",17,"#FFF5E9",true);
            score.TextWrapping=TextWrapping.Wrap;notation.Children.Add(caption);notation.Children.Add(score);console.Children.Add(notation);
            var row=new Grid{Margin=new Thickness(8,0,8,9)};
            for(int col=0;col<40;col++)row.ColumnDefinitions.Add(new ColumnDefinition());
            row.RowDefinitions.Add(new RowDefinition{Height=new GridLength(3,GridUnitType.Star)});
            row.RowDefinitions.Add(new RowDefinition{Height=new GridLength(2,GridUnitType.Star)});
            Grid.SetRow(row,1);console.Children.Add(row);root.Children.Add(console);
            for(int i=0;i<Keys.Length;i++){
                int note=i;bool accidental=i>=WhiteCount;
                var b=new Button{Padding=new Thickness(0),Margin=new Thickness(1),Cursor=Cursors.Hand,
                    HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Stretch,
                    Template=KeyFace(),BorderThickness=new Thickness(0)};
                var labels=new StackPanel{Margin=new Thickness(0,2,0,8),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Center};
                var top=Text(Pitch[i],accidental?10:12,accidental?"#E4D8DD":"#745F70",true);top.HorizontalAlignment=HorizontalAlignment.Center;labels.Children.Add(top);
                var key=Text(Keys[i].ToString(),accidental?17:23,accidental?"#FCF2E1":"#382B42",true);
                key.HorizontalAlignment=HorizontalAlignment.Center;labels.Children.Add(key);
                Grid.SetColumn(b,KeyColumns[i]);Grid.SetColumnSpan(b,accidental?2:4);Grid.SetRowSpan(b,accidental?1:2);
                Panel.SetZIndex(b,accidental?1:0);
                b.Content=labels;AutomationProperties.SetName(b,"琴键 "+Keys[i]+" "+Pitch[i]);
                b.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;b.Focus();b.CaptureMouse();Press(note,2);};
                b.PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){e.Handled=true;Release(note,2);if(b.IsMouseCaptured)b.ReleaseMouseCapture();};
                b.LostMouseCapture+=delegate{Release(note,2);};
                var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
                pulse.Tick+=delegate{pulse.Stop();Release(note,4);};pulses[i]=pulse;
                b.Click+=delegate{Press(note,4);pulse.Stop();pulse.Start();};
                keys[i]=b;row.Children.Add(b);
            }
            pieces.SelectionChanged+=delegate{ResetLesson();};
            restart.Click+=delegate{ResetLesson();};
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(pieces.IsDropDownOpen || Keyboard.Modifiers!=ModifierKeys.None)return;
                if(e.Key==Key.Space && !pieces.IsKeyboardFocusWithin && !restart.IsKeyboardFocusWithin){
                    e.Handled=true;if(!e.IsRepeat){pedal=true;audio.Sustain(true);Update();}return;
                }
                int i=Array.IndexOf(Keys,e.Key);if(i<0)return;
                e.Handled=true;if(!e.IsRepeat)Press(i,1);
            };
            PreviewKeyUp+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Space && pedal){pedal=false;audio.Sustain(false);Update();e.Handled=true;return;}
                int i=Array.IndexOf(Keys,e.Key);if(i>=0){Release(i,1);e.Handled=true;}
            };
            Activated+=delegate{audio.Warm();Update();};
            Loaded+=delegate{keys[0].Focus();};
            Deactivated+=delegate{Silence();audio.Suspend();};
            Closed+=delegate{closed=true;Silence();audio.Dispose();};
            pieces.SelectedIndex=0;
        }
        static SolidColorBrush Ink(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
        static ControlTemplate KeyFace()
        {
            var rim=new FrameworkElementFactory(typeof(Border));rim.Name="rim";
            rim.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            rim.SetValue(Border.BorderThicknessProperty,new Thickness(2));rim.SetValue(Border.CornerRadiusProperty,new CornerRadius(3,3,8,8));
            rim.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var template=new ControlTemplate(typeof(Button)){VisualTree=rim};
            var focus=new Trigger{Property=IsKeyboardFocusedProperty,Value=true};
            focus.Setters.Add(new Setter(Border.BorderBrushProperty,Ink("#AD8776"),"rim"));template.Triggers.Add(focus);
            return template;
        }
        static readonly Brush Ivory=new LinearGradientBrush(Color.FromRgb(225,211,205),Color.FromRgb(255,250,236),90);
        static readonly Brush Ebony=new LinearGradientBrush(Color.FromRgb(71,63,76),Color.FromRgb(37,30,40),90);
        static readonly Brush EbonyDown=new LinearGradientBrush(Color.FromRgb(98,68,108),Color.FromRgb(118,75,128),90);
        static readonly Brush Pressed=new LinearGradientBrush(Color.FromRgb(161,122,161),Color.FromRgb(236,204,222),90);
        static readonly Brush Guide=new LinearGradientBrush(Color.FromRgb(231,186,126),Color.FromRgb(255,239,193),90);
        static TextBlock Text(string content,int size,string color,bool bold)
        {return new TextBlock{Text=content,FontSize=size,Foreground=Ink(color),VerticalAlignment=VerticalAlignment.Center,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};}
        int Wanted {get{return song==0 || finished ? -1 : ScoreNotes.IndexOf(Phrases[song][phrase][beat]);}}
        void ResetLesson()
        {
            Silence();
            song=Math.Max(0,pieces.SelectedIndex);phrase=beat=played=0;finished=false;restart.Visibility=song==0?Visibility.Collapsed:Visibility.Visible;
            Say(song==0?"violin":"map",song==0?"我替你看着谱架。先落一个音，或一起按 A、D、G 试试和弦。":"我替你翻谱。跟着金色琴键弹，想在某一拍多停一会儿也可以。",false);
            Update();
        }
        void Say(string pose,string words,bool echo)
        {
            app.ShowArt(face,pose);voice.Text=words;
            if(echo)app.CheerAtGame(pose,words);
        }
        void Update()
        {
            int wanted=Wanted;
            for(int i=0;i<Keys.Length;i++){
                bool sharp=i>=WhiteCount;
                keys[i].Background=sources[i]!=0?(sharp?EbonyDown:Pressed):i==wanted?Guide:sharp?Ebony:Ivory;
            }
            if(song==0) {
                caption.Text="自由弹奏";score.Text="原声钢琴　·　十六键";
            }else if(finished){
                caption.Text=Titles[song];score.Text="全曲合奏完成";
            }else{
                var line=Phrases[song][phrase];caption.Text=Titles[song]+"　·　第 "+(phrase+1)+" / "+Phrases[song].Length+" 句";
                score.Text=string.Join("   ",line.Select((c,i)=>i==beat?"〔"+Keys[ScoreNotes.IndexOf(c)]+"〕":Keys[ScoreNotes.IndexOf(c)].ToString()));
            }
            var chord=Enumerable.Range(0,Keys.Length).Where(i=>sources[i]!=0).OrderBy(i=>ConcertPiano.Midi[i]).Select(i=>Pitch[i]).ToArray();
            string notes=chord.Length==0?"B3 – D5":string.Join(" + ",chord);
            if(chord.Length>5)notes=chord.Length+" 音和弦";
            string soundState=app.State.Quiet?"安静模式":app.State.GameMuted?"游戏音效已静音":app.State.GameVolume<=0?"游戏音量为零":"";
            if(pedal)notes+="　·　延音踏板";
            tone.Text=soundState.Length==0?notes:notes+"　·　"+soundState;
        }
        void Press(int i,int source)
        {
            if(closed || (sources[i]&source)!=0)return;
            bool newNote=sources[i]==0;sources[i]|=source;
            if(!newNote)return;
            audio.On(i);
            if(audio.Unavailable)Say("think","声音设备暂时没有接通，键位和跟弹提示都还在。",false);
            if(song!=0 && !finished){
                if(i!=Wanted)Say("wave","再看一眼金色的 "+Keys[Wanted]+" 键，我们从这一拍接上。",false);
                else{
                    beat++;
                    if(beat==Phrases[song][phrase].Length){
                        beat=0;phrase++;
                        if(phrase==Phrases[song].Length){finished=true;Say("cheer",app.GameAside("pianoEnd","最后一个音还在响呢。你把整首曲子送到我手里啦。"),true);}
                        else Say("happy",app.GameAside("pianoPhrase",phrase%2==1?"这一句我听见啦。下一行谱子已经替你翻好。":"我们合上啦，照你的速度往下弹。"),true);
                    }
                }
            }else if(song==0){
                played++;
                if(DateTime.UtcNow>=nextAside && sources.Count(s=>s!=0)>=3){
                    Say("cheer",app.GameAside("pianoChord","这几个音叠在一起好暖，我都想把尾巴绕在琴凳旁听了。"),true);nextAside=DateTime.UtcNow.AddSeconds(8);
                }else if(played%12==0 && DateTime.UtcNow>=nextAside){
                    Say("violin","这一小段我喜欢。给它留一拍空白，再听听下一句？",true);nextAside=DateTime.UtcNow.AddSeconds(8);
                }
            }
            Update();
        }
        void Release(int i,int source)
        {
            if((sources[i]&source)==0)return;
            sources[i]&=~source;if(sources[i]==0)audio.Off(i);Update();
        }
        internal void Silence()
        {
            pedal=false;audio.Silence();
            for(int i=0;i<Keys.Length;i++){sources[i]=0;if(pulses[i]!=null)pulses[i].Stop();}
            if(keys[Keys.Length-1]!=null)Update();
        }
    }
}
