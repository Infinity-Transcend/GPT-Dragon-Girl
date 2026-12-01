using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Lunaria
{
    public partial class PetState
    {
        public int GameVolume = 70;
        public bool GameMuted;
        public int ChimeBest, CanalBest;
    }

    internal enum GameCue { Start, Note, Catch, Combo, Miss, Turn, Water, Hint, Finish }

    // Each short PCM voice has a separate waveOut handle. Bell tails can ring
    // together; the soundtrack's MediaPlayer and the Windows mixer stay independent.
    internal sealed class GameSound : IDisposable
    {
        const int SampleRate = 32000;
        static readonly double[] scale = { 392, 493.883, 587.33, 739.99, 880, 987.77 };
        internal static readonly double[] PianoScale = {261.625565,293.664768,329.627557,349.228231,391.995436,440,493.883301,523.251131};
        readonly Dictionary<int,short[]> cache = new Dictionary<int,short[]>();
        readonly List<Voice> playing = new List<Voice>();
        readonly DispatcherTimer reap = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
        readonly PetState state;
        internal bool DeviceAvailable { get; private set; }

        internal GameSound(PetState state) { this.state = state; reap.Tick += delegate { Reap(); }; }
        internal static short[] Tone(GameCue cue, int key)
        {
            double length = cue == GameCue.Finish ? .80 : cue == GameCue.Start ? .48 :
                cue == GameCue.Combo ? .46 : cue == GameCue.Note ? .52 : cue == GameCue.Miss ? .16 : .24;
            var result = new short[(int)(length*SampleRate)];
            double pitch = scale[(key % scale.Length + scale.Length) % scale.Length];
            if (cue==GameCue.Note) pitch=2*PianoScale[((key%8)+8)%8];
            if (cue == GameCue.Miss) pitch = 207.65;
            if (cue == GameCue.Turn) pitch = 360;
            if (cue == GameCue.Start || cue == GameCue.Finish) pitch = 392;
            int voices = cue == GameCue.Finish ? 4 : cue == GameCue.Start || cue == GameCue.Combo ? 3 : 1;
            double[] chord = { 1, 1.25, 1.5, 2 };
            for (int i = 0; i < result.Length; i++) {
                double t = i / (double)SampleRate, value = 0;
                for (int v=0; v<voices; v++) {
                    double u = t - v*(cue == GameCue.Finish ? .105 : .065);
                    if (u < 0) continue;
                    double angle = 2*Math.PI*pitch*chord[v]*u;
                    double env = (1-Math.Exp(-u*550)) * Math.Exp(-u*(cue == GameCue.Turn ? 30 : 8.5));
                    double note = Math.Sin(angle)+.32*Math.Sin(2.004*angle)*Math.Exp(-u*10)+.15*Math.Sin(3.01*angle);
                    if (cue == GameCue.Water) note = Math.Sin(angle*(1+.16*Math.Exp(-u*17)))+.22*Math.Sin(2*angle);
                    value += env*note;
                }
                // Fade out even the short UI tap to avoid abrupt DAC steps.
                result[i]=(short)(19000*Math.Tanh(value*.86)*Math.Min(1,(length-t)*140));
            }
            return result;
        }

        internal void Play(GameCue cue,int key)
        {
            if (state.Quiet || state.GameMuted || state.GameVolume<=0) { Stop(); return; }
            Reap();
            if (playing.Count >= 8) { playing[0].Close(); playing.RemoveAt(0); }
            int range=cue==GameCue.Note ? PianoScale.Length : scale.Length;
            int id=(int)cue*8 + ((key%range+range)%range);
            short[] samples;
            if (!cache.TryGetValue(id,out samples)) cache[id] = samples = Tone(cue,key);
            var voice = Voice.Open(samples,Math.Min(100,state.GameVolume)/100.0);
            DeviceAvailable = voice != null;
            if (voice != null) { playing.Add(voice); reap.Start(); }
        }
        void Reap()
        {
            for (int i=playing.Count-1;i>=0;i--) {
                if (state.Quiet || state.GameMuted || state.GameVolume<=0 || playing[i].Done) { playing[i].Close(); playing.RemoveAt(i); }
            }
            if (playing.Count==0) reap.Stop();
        }
        internal void Stop() { reap.Stop(); foreach (var voice in playing) voice.Close(); playing.Clear(); }
        public void Dispose() { Stop(); cache.Clear(); }

        [StructLayout(LayoutKind.Sequential, Pack=2)] struct Format
        {
            public ushort tag, channels; public uint rate, bytes; public ushort align, bits, extra;
        }
        [StructLayout(LayoutKind.Sequential)] struct Header
        {
            public IntPtr data; public uint size, recorded; public UIntPtr user;
            public uint flags, loops; public IntPtr next; public UIntPtr reserved;
        }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr device,IntPtr header,int bytes);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr device,IntPtr header,int bytes);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr device,IntPtr header,int bytes);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr device);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr device);

        sealed class Voice
        {
            IntPtr device, data, header;
            bool prepared;
            static readonly int Size = Marshal.SizeOf(typeof(Header));
            static readonly int FlagOffset = Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
            internal bool Done { get { return (Marshal.ReadInt32(header,FlagOffset)&1)!=0; } }
            internal static Voice Open(short[] pcm,double volume)
            {
                var self = new Voice();
                var format = new Format { tag=1, channels=1, rate=SampleRate, bytes=SampleRate*2, align=2, bits=16 };
                if (waveOutOpen(out self.device,UInt32.MaxValue,ref format,IntPtr.Zero,IntPtr.Zero,0)!=0) return null;
                bool submitted = false;
                try {
                    short[] scaled = new short[pcm.Length];
                    for (int i=0;i<pcm.Length;i++) scaled[i]=(short)(pcm[i]*volume);
                    self.data=Marshal.AllocHGlobal(pcm.Length*2); Marshal.Copy(scaled,0,self.data,scaled.Length);
                    self.header=Marshal.AllocHGlobal(Size);
                    Marshal.StructureToPtr(new Header{ data=self.data, size=(uint)(pcm.Length*2) },self.header,false);
                    self.prepared=waveOutPrepareHeader(self.device,self.header,Size)==0;
                    submitted=self.prepared && waveOutWrite(self.device,self.header,Size)==0;
                    return submitted ? self : null;
                } finally { if (!submitted) self.Close(); }
            }
            internal void Close()
            {
                if (prepared) { if (!Done) waveOutReset(device); waveOutUnprepareHeader(device,header,Size); }
                waveOutClose(device);
                if (header!=IntPtr.Zero) Marshal.FreeHGlobal(header);
                if (data!=IntPtr.Zero) Marshal.FreeHGlobal(data);
            }
        }
    }

    public sealed partial class Companion
    {
        GameSound gameSounds;
        DateTime nextGameComment;
        ArcadeWindow bellWindow, canalWindow;
        PianoWindow pianoWindow;
        internal bool AnyArcadeOpen { get { return game != null || bellWindow != null || canalWindow != null || pianoWindow!=null; } }
        internal bool ArcadeEngaged { get { return (game!=null && game.IsActive) ||
            (bellWindow!=null && bellWindow.IsActive) || (canalWindow!=null && canalWindow.IsActive) || (pianoWindow!=null && pianoWindow.IsActive); } }
        internal bool GameSoundReady { get { return gameSounds!=null && gameSounds.DeviceAvailable; } }
        internal void Sound(GameCue cue,int key=0)
        {
            if (gameSounds==null) gameSounds=new GameSound(State);
            gameSounds.Play(cue,key);
        }
        internal void CloseGameAudio() { if (gameSounds!=null) { gameSounds.Dispose(); gameSounds=null; } if(pianoWindow!=null)pianoWindow.Silence(); }
        internal void OpenPiano()
        {
            if(pianoWindow!=null){if(pianoWindow.WindowState==System.Windows.WindowState.Minimized)pianoWindow.WindowState=System.Windows.WindowState.Normal;pianoWindow.Activate();return;}
            pianoWindow=new PianoWindow(this);pianoWindow.Closed+=delegate{pianoWindow=null;};pianoWindow.Show();
        }
        internal void CheerAtGame(string art,string words)
        {
            if(pet==null || !pet.IsVisible || State.Quiet || State.Sleeping || FocusStatus!="idle" || DateTime.UtcNow<nextGameComment) return;
            nextGameComment=DateTime.UtcNow.AddSeconds(10);
            pet.Say(words,art);
        }
        internal void OpenArcade(bool bells)
        {
            var window=bells ? bellWindow : canalWindow;
            if (window!=null) {
                if(window.WindowState==System.Windows.WindowState.Minimized) window.WindowState=System.Windows.WindowState.Normal;
                window.Activate(); return;
            }
            var opened=new ArcadeWindow(this,bells);
            if(bells) bellWindow=opened; else canalWindow=opened;
            opened.Closed+=delegate { if(bells) bellWindow=null; else canalWindow=null; };
            opened.Show();
        }
        internal void RecordArcade(bool bells,int value)
        {
            if (bells) State.ChimeBest=Math.Max(State.ChimeBest,value);
            else State.CanalBest=Math.Max(State.CanalBest,value);
            State.Bond=PetState.Meter(State.Bond+1); Save();
        }
    }
}
