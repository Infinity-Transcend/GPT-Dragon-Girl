using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace Lunaria
{
    public partial class PetState
    {
        public List<string> MusicFiles = new List<string>();
        public string SelectedTrack = "";
        public int MusicVolume = 45, MusicRepeat;

        internal void NormalizeMusic()
        {
            if (MusicFiles == null) MusicFiles = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MusicFiles.RemoveAll(s => !LocalMusic.Supported(s) || !seen.Add(s));
            SelectedTrack = MusicFiles.FirstOrDefault(s=>string.Equals(s,SelectedTrack,StringComparison.OrdinalIgnoreCase)) ?? MusicFiles.FirstOrDefault() ?? "";
            MusicVolume = Math.Max(0,Math.Min(100,MusicVolume));
            if (MusicRepeat < 0 || MusicRepeat >= LocalMusic.Modes.Length) MusicRepeat=0;
        }
    }

    internal sealed class LocalMusic : IDisposable
    {
        private readonly Companion app;
        private MediaPlayer player;
        private bool wantsPlay;
        internal bool Ready { get; private set; }
        internal bool Playing { get { return wantsPlay && Ready; } }
        internal bool Loading { get { return player != null && !Ready; } }
        internal string Problem {get; private set;}
        internal int Revision {get; private set;}
        internal double Position {get { return Ready ? player.Position.TotalSeconds : 0; }}
        internal double Duration {get { return Ready && player.NaturalDuration.HasTimeSpan ? player.NaturalDuration.TimeSpan.TotalSeconds : 0; }}
        internal static readonly string[] Modes={"顺序播放","列表循环","单曲循环","随机播放"};
        const int ShuffleMode=3;
        readonly Random random=new Random();
        MusicShuffle shuffle;
        MusicShuffle Shuffle { get { return shuffle ?? (shuffle=new MusicShuffle(random,player==null ? "" : app.State.SelectedTrack)); } }
        internal void CycleMode()
        {
            app.State.MusicRepeat=(app.State.MusicRepeat+1)%Modes.Length;
            shuffle=null;
            app.Save();
        }
        private static readonly string[] Extensions={".mp3",".wav",".flac",".m4a",".aac",".wma"};
        internal LocalMusic(Companion app) { this.app=app; }
        internal static bool Supported(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length<4 || !char.IsLetter(path[0]) || path[1]!=':' ||
                (path[2]!='\\' && path[2]!='/') || path.IndexOfAny(Path.GetInvalidPathChars())>=0) return false;
            return Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }

        internal int Import(IEnumerable<string> files)
        {
            int count=0;
            foreach(string file in files) {
                if (!Supported(file) || !File.Exists(file)) continue;
                var full=Path.GetFullPath(file);
                if (app.State.MusicFiles.Contains(full,StringComparer.OrdinalIgnoreCase)) continue;
                app.State.MusicFiles.Add(full); count++;
            }
            if(count!=0) {
                if(string.IsNullOrEmpty(app.State.SelectedTrack)) app.State.SelectedTrack=app.State.MusicFiles[0];
                Revision++; app.Save();
            }
            return count;
        }

        internal void Remove(string file)
        {
            int index=app.State.MusicFiles.IndexOf(file);
            if(index<0) return;
            app.State.MusicFiles.RemoveAt(index);
            if(app.State.SelectedTrack==file) {
                Close(); Problem=null;
                app.State.SelectedTrack = app.State.MusicFiles.Count==0 ? "" : app.State.MusicFiles[Math.Min(index,app.State.MusicFiles.Count-1)];
            }
            if(shuffle!=null) shuffle.Remove(file);
            Revision++; app.Save();
        }

        internal void SetVolume(int percent)
        {
            app.State.MusicVolume=Math.Max(0,Math.Min(100,percent));
            if(player!=null) player.Volume=app.State.MusicVolume/100.0;
        }

        internal void Toggle()
        {
            if(player==null) {
                Play(app.State.MusicRepeat==ShuffleMode ? Shuffle.Step(app.State.MusicFiles,1) : app.State.SelectedTrack);
                return;
            }
            wantsPlay=!wantsPlay;
            if(Ready) { if(wantsPlay) player.Play(); else player.Pause(); }
            Revision++;
        }

        internal void Play(string file)
        {
            if(string.IsNullOrEmpty(file) || !app.State.MusicFiles.Contains(file)) return;
            if(app.State.MusicRepeat==ShuffleMode) Shuffle.Select(file);
            if(file==app.State.SelectedTrack && player!=null) {
                wantsPlay=true; if(Ready) player.Play(); Revision++; return;
            }
            Close(); Problem=null;
            if (app.State.SelectedTrack!=file) {app.State.SelectedTrack=file; app.Save();}
            Revision++;
            if(!File.Exists(file)) {Problem="找不到这个文件。可移除曲目，再从新位置导入。"; return;}
            var media=new MediaPlayer();
            player=media; wantsPlay=true;
            media.Volume=app.State.MusicVolume/100.0;
            media.MediaOpened+=delegate {
                if(player!=media) return;
                Ready=true; Revision++;
                if(wantsPlay) media.Play();
            };
            media.MediaFailed+=delegate {
                if(player!=media) return;
                Close(); Problem="无法解码这首曲子，请检查文件或尝试 MP3、WAV。"; Revision++;
            };
            media.MediaEnded+=delegate {
                if(player!=media) return;
                if(app.State.MusicRepeat==ShuffleMode) { Step(1); return; }
                if(app.State.MusicRepeat==2) { media.Position=TimeSpan.Zero; media.Play(); return; }
                int next=app.State.MusicFiles.IndexOf(file)+1;
                if(next>=app.State.MusicFiles.Count && app.State.MusicRepeat==0) { wantsPlay=false; media.Stop(); Revision++; return; }
                if(app.State.MusicFiles.Count==1) { media.Position=TimeSpan.Zero; media.Play(); return; }
                Play(app.State.MusicFiles[next%app.State.MusicFiles.Count]);
            };
            try { media.Open(new Uri(file,UriKind.Absolute)); }
            catch(Exception e) {
                if(!(e is ArgumentException || e is InvalidOperationException || e is IOException || e is NotSupportedException)) throw;
                Close(); Problem="这首曲子暂时无法打开。"; Revision++;
            }
        }

        internal void Step(int delta)
        {
            int n=app.State.MusicFiles.Count;
            if(n==0) return;
            if(app.State.MusicRepeat==ShuffleMode){
                string target=delta<0 && player==null ? Shuffle.Current : Shuffle.Step(app.State.MusicFiles,delta);
                if(string.IsNullOrEmpty(target)) target=app.State.SelectedTrack;
                if(target==app.State.SelectedTrack && Ready) Seek(0);
                Play(target);
                return;
            }
            int i=(app.State.MusicFiles.IndexOf(app.State.SelectedTrack)+delta+n)%n;
            if(n==1 && Ready) Seek(0);
            Play(app.State.MusicFiles[i]);
        }
        internal void Seek(double seconds)
        {
            if(Ready && Duration>0 && !double.IsNaN(seconds)) player.Position=TimeSpan.FromSeconds(Math.Max(0,Math.Min(Duration,seconds)));
        }
        private void Close()
        {
            var old=player; player=null; Ready=false; wantsPlay=false;
            if(old!=null) old.Close();
        }
        public void Dispose(){Close();}
    }

    public sealed partial class Companion
    {
        LocalMusic music;
        internal LocalMusic Music {get { return music ?? (music=new LocalMusic(this)); }}
    }
}
