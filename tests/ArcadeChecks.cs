using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Lunaria
{
    internal static partial class Checks
    {
        internal static void ArcadeShot(Window win,string name,string dir) { Snapshot(win,name,dir); }
        internal static T ArcadeFind<T>(Window win,Predicate<T> filter) where T:DependencyObject {
            return FindChild<T>((DependencyObject)win.Content,filter);
        }
    }
    internal static class ArcadeChecks
    {
        static Button ByName(Window win,string name)
        {return Checks.ArcadeFind<Button>(win,b=>AutomationProperties.GetName(b)==name);}
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static List<int> Watch(ArcadeWindow win)
        {
            var notes=new List<int>();
            for(int i=0;i<30;i++) {
                win.Advance();
                var lit=Checks.ArcadeFind<Button>(win,b=>AutomationProperties.GetName(b).EndsWith(" 正在响"));
                if(lit!=null) notes.Add(Int32.Parse(AutomationProperties.GetName(lit).Split(' ')[1])-1);
                if(Checks.ArcadeFind<TextBlock>(win,t=>t.Text.StartsWith("轮到你  ·"))!=null)return notes;
            }
            throw new InvalidOperationException("风铃示范未交还演奏权。");
        }
        static void Ring(ArcadeWindow win,int index)
        {
            Click(Checks.ArcadeFind<Button>(win,b=>AutomationProperties.GetName(b).StartsWith("风铃 "+(index+1)+" ")));
        }
        static void KeyStroke(Window window,Key key,bool pressed)
        {
            var handle=new WindowInteropHelper(window).EnsureHandle();
            var e=new KeyEventArgs(Keyboard.PrimaryDevice,HwndSource.FromHwnd(handle),Environment.TickCount,key) {
                RoutedEvent=pressed?Keyboard.PreviewKeyDownEvent:Keyboard.PreviewKeyUpEvent
            };
            window.RaiseEvent(e);
            if(!e.Handled)throw new InvalidOperationException("Unmapped musical key: "+key);
        }
        static void CheckPiano(Companion app,Action<bool,string> expect,string snapshots)
        {
            var piano=new PianoWindow(app);
            try {
                var extended=new[]{Key.Z,Key.L,Key.W,Key.E,Key.T,Key.Y,Key.U,Key.O};
                var extraPitch=new[]{"B3","D5","C♯4","D♯4","F♯4","G♯4","A♯4","C♯5"};
                for(int j=0;j<extended.Length;j++){
                    KeyStroke(piano,extended[j],true);
                    if(ByName(piano,"琴键 "+extended[j]+" "+extraPitch[j])==null ||
                        Checks.ArcadeFind<TextBlock>(piano,b=>b.Text.StartsWith(extraPitch[j]+"　·"))==null)
                        throw new InvalidOperationException("Unplayable additional key "+extended[j]);
                    KeyStroke(piano,extended[j],false);
                }
                expect(true,"Eight additional keys extend the preserved home row to sixteen chromatic notes");
                KeyStroke(piano,Key.A,true);KeyStroke(piano,Key.D,true);KeyStroke(piano,Key.G,true);
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.StartsWith("C4 + E4 + G4"))!=null,"A, D and G enter a simultaneous triad through production key events");
                KeyStroke(piano,Key.D,false);
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.StartsWith("C4 + G4"))!=null,"Releasing one piano key preserves the two remaining notes");
                KeyStroke(piano,Key.Space,true);KeyStroke(piano,Key.A,false);KeyStroke(piano,Key.G,false);
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.StartsWith("B3 – D5　·　延音踏板"))!=null,
                    "Space holds the sustain pedal as the final keys lift");
                KeyStroke(piano,Key.Space,false);
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.StartsWith("B3 – D5") && !t.Text.Contains("踏板"))!=null,
                    "Releasing Space lifts the damper pedal");
                piano.Silence();
                var choice=Checks.ArcadeFind<ComboBox>(piano,c=>AutomationProperties.GetName(c)=="选择弹奏曲目");choice.SelectedIndex=3;
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.Contains("已静音") || t.Text.Contains("安静模式"))!=null,"Muted instrument explains the active sound setting");
                Checks.ArcadeShot(piano,"piano",snapshots);
                KeyStroke(piano,Key.K,true);KeyStroke(piano,Key.K,false);
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.Contains("从这一拍接上"))!=null,"A wrong guided note receives a retry at the same beat");
                foreach(char ch in "ADGKGDSFHGFSDGHKJGDFSGDSA"){
                    Key note=(Key)Enum.Parse(typeof(Key),ch.ToString());KeyStroke(piano,note,true);KeyStroke(piano,note,false);
                }
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text=="全曲合奏完成")!=null,"Piano reads all four score phrases and completes the whole melody");
                Click(ByName(piano,"从头弹"));
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text.Contains("第 1 / 4 句"))!=null,"Completed piece can be restarted");
                choice.SelectedIndex=4;
                foreach(char ch in "ZADGSTHOLLJUHGESA"){
                    Key note=(Key)Enum.Parse(typeof(Key),ch.ToString());KeyStroke(piano,note,true);KeyStroke(piano,note,false);
                }
                expect(Checks.ArcadeFind<TextBlock>(piano,t=>t.Text=="全曲合奏完成")!=null,"New chromatic étude plays both range endpoints and four black keys");
            }finally{piano.Close();}
        }
        internal static void Run(Companion app,Action<bool,string> expect,string snapshots)
        {
            var tones=ConcertPiano.Tones;
            expect(tones.Length==16 && ConcertPiano.Midi.OrderBy(m=>m).SequenceEqual(Enumerable.Range(59,16)),
                "Piano covers every semitone from B3 through D5");
            foreach(var tone in tones){
                double head=0,tail=0;
                for(int k=1000;k<7000;k++){head+=(double)tone[k]*tone[k];tail+=(double)tone[k+64000]*tone[k+64000];}
                if(head<1e8 || tail>=head*.49 || tone[0]!=0 || tone[tone.Length-1]!=0)
                    throw new InvalidOperationException("Unexpected hammer attack or soundboard decay");
            }
            expect(true,"Sixteen piano notes have a quiet attack boundary, decaying resonance and silent tail");
            var sounds=new HashSet<int>();
            foreach(GameCue cue in Enum.GetValues(typeof(GameCue))) {
                var pcm=GameSound.Tone(cue,2);
                if(pcm.Length<2000||pcm.Max()<3000||Math.Abs((int)pcm[pcm.Length-1])>100)
                    throw new InvalidOperationException("Invalid PCM envelope: "+cue);
                int digest=0;for(int i=0;i<pcm.Length;i+=31)digest=unchecked(digest*31+pcm[i]);
                sounds.Add(digest);
            }
            expect(sounds.Count>=7,"Synthesized game cues are audible PCM with distinct click, bell, miss, combo and cadence envelopes");
            var pitches=Enumerable.Range(0,8).Select(i=>GameSound.Tone(GameCue.Note,i)).ToList();
            expect(pitches.Select(p=>BitConverter.ToInt32(new byte[]{(byte)p[300],(byte)p[403],(byte)p[510],(byte)p[713]},0)).Distinct().Count()==8,
                "All eight wind bells synthesize distinct pitches");
            var rng=new Random(1948);
            for(int n=3;n<=5;n++)for(int sample=0;sample<100;sample++){
                var b=new CanalBoard(n,rng);
                if(b.Complete) throw new InvalidOperationException("预先完成的水渠");
                for(int j=0;j<b.Ports.Length;j++){int before=b.Ports[j];for(int r=0;r<4&&!b.Complete;r++)b.Rotate(j);
                    if(!b.Complete&&b.Ports[j]!=before)throw new InvalidOperationException("旋转没有闭环");}
                int cap=n*n;while(!b.Complete&&cap-->0)b.Hint();
                if(!b.Complete||b.Score<=0)throw new InvalidOperationException("Unsolvable canal");
            }
            expect(true,"All 300 generated 3x3 through 5x5 canal puzzles have a solvable connected waterway");
            bool muted=app.State.GameMuted;app.State.GameMuted=true;
            var garden=new ArcadeWindow(app,false);
            try {
                KeyStroke(garden,Key.Right,true);KeyStroke(garden,Key.Space,true);
                expect(Checks.ArcadeFind<TextBlock>(garden,t=>t.Text.Contains("转动 1 次"))!=null,"Canal starts directly from arrow keys and Space rotates once");
                Checks.ArcadeShot(garden,"canal",snapshots);
                Click(ByName(garden,"暂停"));
                expect(ByName(garden,"继续")!=null,"Canal pauses without resetting the board");
                KeyStroke(garden,Key.Down,true);KeyStroke(garden,Key.Space,true);
                expect(Checks.ArcadeFind<TextBlock>(garden,t=>t.Text.Contains("转动 2 次"))!=null,"Arrow input resumes a paused canal and subsequent Space works");
                for(int i=0;i<10&&ByName(garden,"再玩一局")==null;i++)Click(ByName(garden,"请她指路"));
                expect(ByName(garden,"再玩一局")!=null && app.State.CanalBest>0,"Canal hints connect the flower and save a separate best score");
            } finally {garden.Close();}
            var chimes=new ArcadeWindow(app,true);
            try {
                KeyStroke(chimes,Key.NumPad8,true);
                expect(Checks.ArcadeFind<Button>(chimes,b=>AutomationProperties.GetName(b)=="风铃 8 星砂 正在响")!=null,
                    "Number-pad 8 plays the highest new bell");
                KeyStroke(chimes,Key.D5,true);
                expect(Checks.ArcadeFind<Button>(chimes,b=>AutomationProperties.GetName(b)=="风铃 5 樱粉 正在响")!=null,
                    "Number-row 5 plays the first new bell");
                Checks.ArcadeShot(chimes,"chimes",snapshots);Click(ByName(chimes,"听第一段"));
                var notes=Watch(chimes);
                Ring(chimes,(notes[0]+1)%4);
                expect(Checks.ArcadeFind<TextBlock>(chimes,t=>t.Text.Contains("再轻轻敲一遍"))!=null,
                    "A wrong note elicits a supportive replay without ending the game");
                chimes.Advance();notes=Watch(chimes);
                Click(ByName(chimes,"暂停"));Click(ByName(chimes,"继续"));
                expect(notes.SequenceEqual(Watch(chimes)),"Resuming bells replays the same phrase");
                for(int round=1;round<=5;round++){
                    foreach(int note in notes)Ring(chimes,note);
                    if(round<5){Click(ByName(chimes,"下一段"));var next=Watch(chimes);
                        if(next.Count!=notes.Count+1||!next.Take(notes.Count).SequenceEqual(notes))throw new InvalidOperationException("Broken melody progression");
                        notes=next;}
                }
                expect(ByName(chimes,"再玩一局")!=null && app.State.ChimeBest>0,"Five interactive melody rounds progress to a saved score and replay");
                CheckPiano(app,expect,snapshots);
            } finally {chimes.Close();app.State.GameMuted=muted;}
        }
    }
}
