using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Lunaria
{
    internal static partial class Checks
    {
        private static void CheckMusicWindow(StudioWindow studio,Companion app)
        {
            studio.ShowPage("home");
            var root=(FrameworkElement)studio.Content;
            FindChild<Button>(root,b=>Equals(b.Content,"打个招呼")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(FindChild<TextBlock>(root,b=>AutomationProperties.GetName(b)=="属性回应" && b.Text.Length>4)!=null,
                "Home greeting returns her full line inside the visible response card");
            studio.ShowPage("music");
            root=(FrameworkElement)studio.Content;
            var import=FindChild<Button>(root,b=>Equals(b.Content,"＋ 导入音乐"));
            var play=FindChild<Button>(root,b=>Equals(b.Content,"播放"));
            Expect(import.IsEnabled && !play.IsEnabled,"Empty music library offers import and disables playback");
            int originalMode=app.State.MusicRepeat;
            var mode=FindChild<Button>(root,b=>Equals(b.Content,LocalMusic.Modes[originalMode]));
            var modes=new HashSet<string>();
            for(int i=0;i<4;i++){
                mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                modes.Add((string)mode.Content);
            }
            Expect(modes.SetEquals(new[]{"顺序播放","列表循环","单曲循环","随机播放"}) && app.State.MusicRepeat==originalMode,
                "The record room cycles through all four labeled modes and returns to the original setting");
            string path=Path.Combine(Path.GetTempPath(),"龙娘-test-"+Guid.NewGuid().ToString("N")+".wav");
            try {
                WriteTestTune(path,220);app.Music.Import(new[]{path});studio.Refresh();
                var list=FindChild<ListBox>(root,b=>AutomationProperties.GetName(b)=="本地曲目");
                Expect(play.IsEnabled && (string)list.SelectedValue==path && list.Items.Count==1,
                    "Imported song is selected in the actual playlist");
                FindChild<Button>(root,b=>Equals(b.Content,"移出曲库")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(File.Exists(path) && list.Items.Count==0 && !play.IsEnabled,"Removing through the playlist keeps the audio file and returns to empty state");
            } finally {app.Music.Remove(path);File.Delete(path);}
        }
        private static void WriteTestTune(string path, int hz)
        {
            const int rate=22050, samples=rate*3;
            using(var writer=new BinaryWriter(File.Create(path))) {
                writer.Write(0x46464952); writer.Write(36+samples*2); writer.Write(0x45564157);
                writer.Write(0x20746D66); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(rate); writer.Write(rate*2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(0x61746164); writer.Write(samples*2);
                for(int i=0;i<samples;i++) writer.Write((short)(450*Math.Sin(2*Math.PI*hz*i/rate)));
            }
        }
        private static void MusicAndGreetingChecks(Companion app,string profile)
        {
            string a=Path.Combine(profile,"琴音 A.wav"),b=Path.Combine(profile,"铃音 B.wav");
            var music=app.Music;
            CheckShuffleOrder();
            try {
                WriteTestTune(a,330); WriteTestTune(b,440);
                Expect(music.Import(new[]{a,b,a,"https://invalid.test/s.wav"})==2,"Import accepts local audio, deduplicates and excludes web addresses");
                music.SetVolume(28);app.State.MusicRepeat=1;app.Save();
                var loaded=new Companion(profile);
                Expect(loaded.State.MusicVolume==28 && loaded.State.MusicRepeat==1 && loaded.State.SelectedTrack==a &&
                    loaded.State.MusicFiles.Count==2 && !loaded.Music.Playing && !loaded.Music.Loading,"Playlist, selection, mode and volume survive restart without auto-play");
                music.CycleMode();music.CycleMode();
                var shuffled=new Companion(profile);
                Expect(shuffled.State.MusicRepeat==3 && !shuffled.Music.Playing && !shuffled.Music.Loading,
                    "Shuffle mode survives reopening the app without auto-starting playback");
                music.CycleMode();
                music.Remove(a);
                Expect(File.Exists(a) && app.State.SelectedTrack==b,"Removing a song keeps its source file");
                File.Delete(b); music.Play(b);
                Expect(!string.IsNullOrEmpty(music.Problem) && !music.Loading,"Missing song gives an actionable error");
                music.Remove(b);
            } finally {music.Dispose();File.Delete(a);File.Delete(b);}
            Expect(DragonVoice.SeasonOf(12,30)==3 && DragonVoice.SeasonOf(12,-30)==1 &&
                DragonVoice.SeasonOf(3,30)==0 && DragonVoice.SeasonOf(2,30)==3,"Seasonal greetings follow local month and chosen hemisphere");
            string pose;
            var voice=new DragonVoice(new Random(11));
            var city=new WeatherPlace {Id="test",Name="测试小城",Latitude=33,Report=new WeatherReport {Temperature=7.5,Feels=4,Code=61,Daylight=true}};
            var lines=new HashSet<string>();
            for(int i=0;i<20;i++) {
                var fresh=voice.DeskGreeting(app.State,city,true,new DateTime(2026,12,1),true,out pose);
                Expect(fresh.Contains("测试小城") && fresh.Contains("7.5°C") && new[]{"rain","leafroof","rainboots","rainbowl","pocketheat","earmuffs","waterbottle"}.Contains(pose),"Return greeting uses selected current temperature and a rain or cold-weather gesture");
                lines.Add(fresh);
                var stale=voice.DeskGreeting(app.State,city,false,new DateTime(2026,12,1),true,out pose);
                var empty=voice.DeskGreeting(app.State,null,false,new DateTime(2026,12,1),false,out pose);
                if(stale.Contains("°C") || empty.Contains("天气卡写着")) throw new Exception("Stale or absent weather spoken as current");
            }
            Expect(lines.Count>=8,"Return greetings rotate the welcome and weather responses");
        }
        private static void CheckShuffleOrder()
        {
            var library=new List<string>{"A","B","C","D"};
            var starts=new HashSet<string>();
            for(int seed=0;seed<16;seed++) {
                var cold=new MusicShuffle(new Random(seed),"");
                string picked=cold.Step(library,1);
                starts.Add(picked);
                if(cold.Step(library,-1)!=picked) throw new InvalidOperationException("Unplayed song in cold shuffle history");
            }
            Expect(starts.SetEquals(library),"Every track can open a cold shuffle session and the first track starts its history");
            var randomOrder=new MusicShuffle(new Random(17),"A");
            var round=new HashSet<string>{"A"};
            string current="A";
            for(int i=1;i<4;i++) {current=randomOrder.Step(library,1);round.Add(current);}
            Expect(round.SetEquals(library),"Each song is heard once in the first shuffle round");
            string first=randomOrder.Step(library,1);
            round=new HashSet<string>{first};
            for(int i=1;i<4;i++)round.Add(randomOrder.Step(library,1));
            Expect(first!=current && round.SetEquals(library),"New rounds include every track and never repeat the previous closer immediately");
            library.Add("E");
            Expect(randomOrder.Step(library,1)=="E","New imports participate in the current shuffle round");
            randomOrder.Select("B");randomOrder.Select("C");
            Expect(randomOrder.Step(library,-1)=="B" && randomOrder.Step(library,1)=="C",
                "Previous and next retrace the actual selected songs");
            randomOrder.Step(library,-1);
            library.Remove("C");randomOrder.Remove("C");
            randomOrder.Select("D");
            Expect(randomOrder.Step(library,-1)=="B" && randomOrder.Step(library,1)=="D",
                "Removing a track and choosing a new one updates forward history");
            library.RemoveAll(t=>t!="D");foreach(var track in new[]{"A","B","E"})randomOrder.Remove(track);
            Expect(randomOrder.Step(library,1)=="D" && randomOrder.Step(library,1)=="D","A one-song shuffle library can repeat");
            library.Clear();randomOrder.Remove("D");
            Expect(randomOrder.Step(library,1)=="" && randomOrder.Step(library,-1)=="","Empty shuffle navigation returns no song");
        }
        private static void PumpUntil(Func<bool> ready,string action,int timeout)
        {
            var elapsed=Stopwatch.StartNew();
            while(!ready() && elapsed.ElapsedMilliseconds<timeout) {
                var frame=new DispatcherFrame();
                var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(25)};
                timer.Tick+=delegate {timer.Stop();frame.Continue=false;};
                timer.Start();Dispatcher.PushFrame(frame);
            }
            if(!ready()) throw new InvalidOperationException("Timed out waiting for "+action);
        }
        private static int CheckPlaybackDevice(string[] args)
        {
            string profile=Path.Combine(Path.GetTempPath(),"龙娘-audio-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            try {
                new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                var app=new Companion(profile);
                var music=app.Music;
                string a=Path.Combine(profile,"乐曲 A.wav"), b=Path.Combine(profile,"乐曲 B.wav");
                try {
                    WriteTestTune(a,330);WriteTestTune(b,440);
                    music.Import(new[]{a,b});music.SetVolume(0); music.Play(a);
                    PumpUntil(()=>music.Playing && music.Position>.12 || music.Problem!=null,"WPF MediaOpened",9000);
                    if(music.Problem!=null) throw new InvalidOperationException(music.Problem);
                    if(Math.Abs(music.Duration-3)>.1) throw new InvalidOperationException("Incorrect WAV duration");
                    if(args.Contains("--mature-toggle")){
                        double before=music.Position;
                        app.SetForm(true);
                        PumpUntil(()=>app.MatureForm && music.Playing && music.Position>before+.12,"audio continues across transformation",2000);
                        if(app.State.SelectedTrack!=a)throw new InvalidOperationException("Transformation changed the current song");
                        Console.WriteLine("PASS Mature transformation keeps the same playing WAV and advances its playback clock.");
                    }
                    music.Toggle();
                    if(music.Playing) throw new InvalidOperationException("Pause failed");
                    music.Seek(2.5);PumpUntil(()=>music.Position>2.3,"Seek",2000);
                    music.Toggle();
                    PumpUntil(()=>app.State.SelectedTrack==b && music.Playing && music.Position>.1,"MediaEnded / automatic next track",6000);
                    music.Step(-1);PumpUntil(()=>app.State.SelectedTrack==a && music.Playing && music.Position>.05,"Previous track",6000);
                    Console.WriteLine("PASS Windows audio engine: decoded two local WAV files, clock advanced, pause, seek, auto-next and previous track.");
                    music.CycleMode();music.CycleMode();music.CycleMode();
                    var c=Path.Combine(profile,"C.wav");WriteTestTune(c,550);music.Import(new[]{c});
                    music.Step(1);
                    string second=app.State.SelectedTrack;
                    if(second==a)throw new InvalidOperationException("Shuffle repeated first track");
                    PumpUntil(()=>music.Playing && music.Position>.05,"shuffle playing second track",6000);
                    music.Seek(2.6);
                    PumpUntil(()=>app.State.SelectedTrack!=second && music.Playing && music.Position>.05,"automatic shuffle advance",6000);
                    string third=app.State.SelectedTrack;
                    if(third==a)throw new InvalidOperationException("Shuffle repeated a song before the round ended");
                    music.Step(-1);
                    PumpUntil(()=>app.State.SelectedTrack==second && music.Playing,"previous in shuffle history",6000);
                    music.Step(1);
                    PumpUntil(()=>app.State.SelectedTrack==third && music.Playing,"next in shuffle history",6000);
                    music.CycleMode();
                    Console.WriteLine("PASS Windows audio engine: shuffle uses each song once, advances on MediaEnded and retraces playback history.");
                    app.State.GameVolume=5;app.State.GameMuted=false;app.State.Quiet=false;
                    app.Sound(GameCue.Catch);
                    if(!app.GameSoundReady) throw new InvalidOperationException("Windows audio output rejected the star catch sound");
                    app.Sound(GameCue.Combo);
                    if(!app.GameSoundReady) throw new InvalidOperationException("Windows audio output rejected overlapping game sounds");
                    Console.WriteLine("PASS Windows waveOut accepted the star click and combo alongside the music player.");
                    for(int i=1;i<args.Length;i++) {
                        if(args[i]=="--mature-toggle")continue;
                        string sample=Path.GetFullPath(args[i]);
                        if(music.Import(new[]{sample})!=1) throw new InvalidOperationException("Unsupported test track: "+Path.GetExtension(sample));
                        music.Play(sample);
                        PumpUntil(()=>music.Playing && music.Position>.1 || music.Problem!=null,"decode "+Path.GetExtension(sample),7000);
                        if(music.Problem!=null || music.Duration<1) throw new InvalidOperationException("Failed to decode "+Path.GetExtension(sample));
                        Console.WriteLine("PASS Windows decoded and played a "+Path.GetExtension(sample)+" test track");
                    }
                } finally {app.CloseGameAudio();music.Dispose();}
                return 0;
            } catch(Exception e) {Console.Error.WriteLine(e);return 1;}
            finally {
                foreach(var file in Directory.GetFiles(profile)) File.Delete(file);
                Directory.Delete(profile);
            }
        }
    }
}
