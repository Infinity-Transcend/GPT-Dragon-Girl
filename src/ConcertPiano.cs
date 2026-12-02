using System;
using System.IO;
using System.Text;

namespace Lunaria
{
    // VSCO 2 CE, Player stereo perspective. Preserve each unlooped hammer strike
    // and its recorded soundboard decay, transposing no more than two semitones.
    internal static class ConcertPiano
    {
        internal const int Rate=32000;
        internal static readonly int[] Midi={60,62,64,65,67,69,71,72,59,74,61,63,66,68,70,73};
        sealed class Bank
        {
            internal readonly short[][] Left=new short[Midi.Length][],Right=new short[Midi.Length][];
        }
        static readonly Lazy<Bank> bank=new Lazy<Bank>(Load);
        internal static short[][] Tones {get{return bank.Value.Left;}}
        internal static short[][] RightTones {get{return bank.Value.Right;}}

        static Bank Load()
        {
            var result=new Bank();
            using(var stream=typeof(ConcertPiano).Assembly.GetManifestResourceStream("piano.upright"))
            using(var file=new BinaryReader(stream)){
                if(Encoding.ASCII.GetString(file.ReadBytes(8))!="DDPIANO1" || file.ReadInt32()!=Rate || file.ReadInt32()!=4)
                    throw new InvalidDataException("Invalid upright piano bank.");
                for(int region=0;region<4;region++){
                    int root=file.ReadInt32(),frames=file.ReadInt32();
                    if(root!=61+region*4 || frames<Rate*4 || frames>Rate*8)throw new InvalidDataException("Invalid upright piano region.");
                    var bytes=file.ReadBytes(frames*4);
                    if(bytes.Length!=frames*4)throw new EndOfStreamException();
                    var stereo=new short[frames*2];
                    Buffer.BlockCopy(bytes,0,stereo,0,bytes.Length);
                    for(int key=0;key<Midi.Length;key++){
                        int semitones=Midi[key]-root;
                        if(semitones < -2 || semitones > 1)continue;
                        double step=Math.Pow(2,semitones/12.0);
                        int length=1+(int)((frames-2)/step);
                        var left=new short[length];var right=new short[length];
                        for(int sample=1;sample<length-1;sample++){
                            double source=sample*step;int index=(int)source;
                            double fraction=source-index;index*=2;
                            left[sample]=(short)(stereo[index]+(stereo[index+2]-stereo[index])*fraction);
                            right[sample]=(short)(stereo[index+1]+(stereo[index+3]-stereo[index+1])*fraction);
                        }
                        result.Left[key]=left;result.Right[key]=right;
                    }
                }
            }
            return result;
        }
    }
}
