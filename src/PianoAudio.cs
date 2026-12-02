using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Lunaria
{
    // The keys share one Windows PCM stream. Small buffers allow a
    // released key to fade independently while other notes are still held.
    internal sealed class PianoAudio : IDisposable
    {
        const int Rate=ConcertPiano.Rate, Frames=256, Count=16;
        const uint CallbackEvent=0x50000;
        readonly PetState state;
        readonly object sync=new object();
        readonly AutoResetEvent wake=new AutoResetEvent(false);
        readonly int[] strikes=new int[Count], heard=new int[Count], age=new int[Count], tailAge=new int[Count];
        readonly bool[] down=new bool[Count];
        readonly double[] level=new double[Count], tailGain=new double[Count], release=new double[Count],mix=new double[Frames*2];
        readonly short[] pcm=new short[Frames*2];
        Thread worker;
        volatile bool stopping, unavailable, warm, ready;
        int blocks;
        bool pedal;
        internal int Submitted {get{return Volatile.Read(ref blocks);}}
        internal bool Unavailable {get{return unavailable;}}
        internal bool Ready {get{return ready;}}
        internal PianoAudio(PetState state){
            this.state=state;
            for(int i=0;i<Count;i++)release[i]=Math.Exp(-1/(Rate*(.066+(74-ConcertPiano.Midi[i])*.0012)));
        }
        bool Audible {get{return !state.Quiet && !state.GameMuted && state.GameVolume>0;}}
        internal void On(int i)
        {
            lock(sync) {
                if(stopping || !Audible || down[i])return;
                strikes[i]++;down[i]=true;
                WakeWorker();
            }
        }
        void WakeWorker()
        {
            if(worker==null){
                worker=new Thread(WriteLoop){Name="Dragon piano",IsBackground=true};worker.Start();
            }
            wake.Set();
        }
        internal void Warm(){lock(sync){if(!stopping && Audible){warm=true;WakeWorker();}}}
        internal void Suspend(){lock(sync){warm=false;Silence();if(!stopping)wake.Set();}}
        internal void Off(int i){lock(sync){down[i]=false;}}
        internal void Sustain(bool held){lock(sync){pedal=held;}}
        internal void Silence()
        {
            lock(sync){pedal=false;Array.Clear(down,0,Count);Array.Clear(level,0,Count);Array.Clear(tailGain,0,Count);Array.Copy(strikes,heard,Count);}
        }
        bool Render()
        {
            lock(sync){
                if(!Audible){Silence();return false;}
                Array.Clear(mix,0,mix.Length);
                var samples=ConcertPiano.Tones;
                var rightSamples=ConcertPiano.RightTones;
                bool any=false;
                for(int n=0;n<strikes.Length;n++){
                    if(strikes[n]!=heard[n]){
                        heard[n]=strikes[n];
                        // Preserve the outgoing string briefly on a fast repeated key.
                        tailAge[n]=age[n];tailGain[n]=level[n];
                        age[n]=0;level[n]=1;
                    }
                    if(level[n]<.0001 && tailGain[n]<.0001)continue;
                    any=true;
                    var note=samples[n];var right=rightSamples[n];
                    for(int i=0;i<Frames;i++){
                        if(tailAge[n]<note.Length && tailGain[n]>=.0001){
                            mix[i*2]+=note[tailAge[n]]*tailGain[n];
                            mix[i*2+1]+=right[tailAge[n]++]*tailGain[n];
                            tailGain[n]*=.995;
                        }else tailGain[n]=0;
                        if(age[n]>=note.Length){level[n]=0;continue;}
                        mix[i*2]+=note[age[n]]*level[n];
                        mix[i*2+1]+=right[age[n]++]*level[n];
                        if(!down[n] && !pedal && age[n]>Rate/30)level[n]*=release[n];
                    }
                }
                double gain=Math.Max(0,Math.Min(100,state.GameVolume))*.01;
                for(int i=0;i<pcm.Length;i++){
                    // A shared soft knee preserves clean single notes and gives dense chords headroom.
                    double value=mix[i]*gain, magnitude=Math.Abs(value);
                    if(magnitude>22000)value=Math.Sign(value)*(22000+10300*(1-Math.Exp(-(magnitude-22000)/10300)));
                    pcm[i]=(short)value;
                }
                return any;
            }
        }
        [StructLayout(LayoutKind.Sequential,Pack=2)] struct Format
        { internal ushort tag,channels;internal uint rate,bytes;internal ushort align,bits,extra; }
        [StructLayout(LayoutKind.Sequential)] struct Header
        { internal IntPtr data;internal uint size,recorded;internal UIntPtr user;internal uint flags,loops;internal IntPtr next;internal UIntPtr reserved; }
        [DllImport("winmm.dll")]static extern int waveOutOpen(out IntPtr handle,uint device,ref Format format,IntPtr callback,IntPtr instance,uint flags);
        [DllImport("winmm.dll")]static extern int waveOutPrepareHeader(IntPtr handle,IntPtr header,int size);
        [DllImport("winmm.dll")]static extern int waveOutUnprepareHeader(IntPtr handle,IntPtr header,int size);
        [DllImport("winmm.dll")]static extern int waveOutWrite(IntPtr handle,IntPtr header,int size);
        [DllImport("winmm.dll")]static extern int waveOutReset(IntPtr handle);
        [DllImport("winmm.dll")]static extern int waveOutClose(IntPtr handle);
        void WriteLoop()
        {
            // Sample preparation happens off the UI thread and outside the note lock.
            var samples=ConcertPiano.Tones;
            while(!stopping) {
                wake.WaitOne();if(stopping)break;
                var fmt=new Format {tag=1,channels=2,rate=Rate,bytes=4*Rate,align=4,bits=16};
                IntPtr device;
                if(waveOutOpen(out device,uint.MaxValue,ref fmt,wake.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,CallbackEvent)!=0){
                    unavailable=true;Silence();continue;
                }
                try{Stream(device);}
                finally{ready=false;waveOutClose(device);}
                // Device open/close also signals the callback event. Wait for a new strike.
                while(!stopping){
                    lock(sync){if(Array.Exists(down,v=>v) || !SameStrikes() || (warm && Audible && !unavailable))break;}
                    wake.WaitOne();
                }
                if(!stopping)wake.Set();
            }
        }
        bool SameStrikes(){for(int i=0;i<Count;i++)if(strikes[i]!=heard[i])return false;return true;}
        void Stream(IntPtr device)
        {
            int bytes=Marshal.SizeOf(typeof(Header)),flagOffset=Marshal.OffsetOf(typeof(Header),"flags").ToInt32();
            var headers=new IntPtr[3];var data=new IntPtr[3];var prepared=new bool[3];var sent=new bool[3];
            try{
                for(int i=0;i<3;i++){
                    data[i]=Marshal.AllocHGlobal(Frames*4);headers[i]=Marshal.AllocHGlobal(bytes);
                    Marshal.StructureToPtr(new Header{data=data[i],size=Frames*4},headers[i],false);
                    prepared[i]=waveOutPrepareHeader(device,headers[i],bytes)==0;
                    if(!prepared[i]){unavailable=true;Silence();return;}
                }
                int slot=0;
                // Prime the Windows mixer when the player opens the instrument.
                // This keeps device startup off the first musical key press.
                if(warm && Audible) {
                    Array.Clear(pcm,0,pcm.Length);Marshal.Copy(pcm,0,data[slot],pcm.Length);
                    if(waveOutWrite(device,headers[slot],bytes)==0){sent[slot]=true;slot=1;}
                }
                ready=true;
                while(!stopping){
                    bool queued=sent[slot] && (Marshal.ReadInt32(headers[slot],flagOffset)&1)==0;
                    if(!queued && Render()){
                        Marshal.Copy(pcm,0,data[slot],pcm.Length);
                        if(waveOutWrite(device,headers[slot],bytes)!=0){unavailable=true;Silence();return;}
                        unavailable=false;Interlocked.Increment(ref blocks);
                        sent[slot]=true;slot=(slot+1)%3;
                    }else{
                        if(!wake.WaitOne(1500) && (!warm || !Audible))break;
                    }
                }
            }finally{
                waveOutReset(device);
                for(int i=0;i<3;i++){
                    if(prepared[i])waveOutUnprepareHeader(device,headers[i],bytes);
                    if(headers[i]!=IntPtr.Zero)Marshal.FreeHGlobal(headers[i]);if(data[i]!=IntPtr.Zero)Marshal.FreeHGlobal(data[i]);
                }
            }
        }
        public void Dispose()
        {
            lock(sync){if(stopping)return;stopping=true;wake.Set();}
            if(worker!=null)worker.Join();
            wake.Dispose();
        }
    }
}
