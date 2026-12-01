using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lunaria
{
    // Decode only the acoustic grand in the Windows General MIDI collection.
    // The OS supplies its samples at runtime; the portable app contains no third-party recordings.
    internal static class ConcertPiano
    {
        internal const int Rate=32000;
        internal static readonly int[] Midi={60,62,64,65,67,69,71,72,59,74,61,63,66,68,70,73};
        static readonly Lazy<short[][]> tones=new Lazy<short[][]>(Load);
        internal static short[][] Tones {get{return tones.Value;}}
        internal static bool Sampled {get;private set;}
        const int Length=Rate*6;

        struct Chunk
        {
            internal string Id;
            internal int Start,End;
            internal int Length {get{return End-Start;}}
        }
        static IEnumerable<Chunk> Children(byte[] bytes,Chunk list)
        {
            int at=list.Start+4;
            while(at<=list.End-8){
                int n=BitConverter.ToInt32(bytes,at+4);
                if(n<0 || n>list.End-at-8)throw new InvalidDataException("Invalid RIFF chunk.");
                yield return new Chunk{Id=Encoding.ASCII.GetString(bytes,at,4),Start=at+8,End=at+8+n};
                at+=8+n+(n&1);
            }
        }
        static bool ListType(byte[] b,Chunk c,string id)
        {return c.Id=="LIST" && c.Length>=4 && Encoding.ASCII.GetString(b,c.Start,4)==id;}
        static Chunk Child(byte[] b,Chunk parent,string id,int minimum)
        {
            foreach(var c in Children(b,parent))if((c.Id==id || ListType(b,c,id)) && c.Length>=minimum)return c;
            throw new InvalidDataException("Missing instrument chunk "+id);
        }
        static short[][] Load()
        {
            try{
                var path=Path.Combine(Environment.SystemDirectory,"drivers","gm.dls");
                var file=new FileInfo(path);
                if(file.Exists && file.Length>=12 && file.Length<64*1024*1024){
                    var result=Decode(File.ReadAllBytes(path));
                    Sampled=true;
                    return result;
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidDataException){}catch(System.Security.SecurityException){}
            return Midi.Select(Model).ToArray();
        }
        static short[][] Decode(byte[] b)
        {
            if(Encoding.ASCII.GetString(b,0,4)!="RIFF" || Encoding.ASCII.GetString(b,8,4)!="DLS ")
                throw new InvalidDataException("Expected DLS.");
            var root=new Chunk{Start=8,End=b.Length};
            var instruments=Child(b,root,"lins",4);
            var pool=Child(b,root,"wvpl",4);
            var cues=Child(b,root,"ptbl",8);
            int header=BitConverter.ToInt32(b,cues.Start);
            if(header<8 || header>cues.Length)throw new InvalidDataException("Invalid pool table.");
            var result=new short[Midi.Length][];
            foreach(var instrument in Children(b,instruments)){
                if(!ListType(b,instrument,"ins "))continue;
                var info=Child(b,instrument,"insh",12);
                if(BitConverter.ToUInt32(b,info.Start+4)!=0 || BitConverter.ToUInt32(b,info.Start+8)!=0)continue;
                foreach(var region in Children(b,Child(b,instrument,"lrgn",4))){
                    if(!ListType(b,region,"rgn ")&&!ListType(b,region,"rgn2"))continue;
                    var bounds=Child(b,region,"rgnh",12);
                    int low=BitConverter.ToUInt16(b,bounds.Start),high=BitConverter.ToUInt16(b,bounds.Start+2);
                    var link=Child(b,region,"wlnk",12);
                    int index=BitConverter.ToInt32(b,link.Start+8);
                    if(index<0 || index>=(cues.Length-header)/4)throw new InvalidDataException("Invalid wave reference.");
                    int offset=BitConverter.ToInt32(b,cues.Start+header+index*4);
                    if(offset<0 || offset>pool.Length-16)throw new InvalidDataException("Invalid wave offset.");
                    int p=pool.Start+4+offset;int size=BitConverter.ToInt32(b,p+4);
                    if(size<4 || size>pool.End-p-8)throw new InvalidDataException("Invalid wave size.");
                    var wave=new Chunk{Start=p+8,End=p+8+size};
                    for(int n=0;n<Midi.Length;n++)if(Midi[n]>=low && Midi[n]<=high)
                        result[n]=Resample(b,wave,Child(b,region,"wsmp",36),Midi[n]);
                }
                break;
            }
            if(result.Any(s=>s==null))throw new InvalidDataException("Incomplete acoustic piano.");
            return result;
        }
        static short[] Resample(byte[] b,Chunk wave,Chunk tuning,int note)
        {
            var fmt=Child(b,wave,"fmt ",16);var data=Child(b,wave,"data",4);
            if(BitConverter.ToInt16(b,fmt.Start)!=1 || BitConverter.ToInt16(b,fmt.Start+2)!=1 ||
               BitConverter.ToInt16(b,fmt.Start+14)!=16)throw new InvalidDataException("Unsupported PCM.");
            int root=BitConverter.ToUInt16(b,tuning.Start+4), cents=BitConverter.ToInt16(b,tuning.Start+6);
            int loop=BitConverter.ToInt32(b,tuning.Start+28), period=BitConverter.ToInt32(b,tuning.Start+32);
            int sourceRate=BitConverter.ToInt32(b,fmt.Start+4);
            if(loop<0 || period<2 || (long)loop+period>data.Length/2 || sourceRate<4000 || sourceRate>192000 ||
                root>127 || Math.Abs(cents)>1200)throw new InvalidDataException("Invalid piano sample.");
            double step=sourceRate/(double)Rate*Math.Pow(2,(note-root+cents/100.0)/12);
            int end=loop+period;
            var result=new short[Length];
            double position=0,envelope=1, fall=Math.Exp(-1.0/(Rate*(1.25+(74-note)*.018)));
            int peak=1;
            for(int j=0;j<end;j++)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(b,data.Start+2*j)));
            double normalize=11000.0/peak;
            for(int i=0;i<Length;i++){
                int a=(int)position, next=a+1==end?loop:a+1;
                int left=BitConverter.ToInt16(b,data.Start+a*2),right=BitConverter.ToInt16(b,data.Start+next*2);
                double attack=Math.Min(1,i/(Rate*.0025));
                double tail=Math.Min(1,(Length-1-i)/(Rate*.18));
                result[i]=(short)((left+(right-left)*(position-a))*envelope*normalize*attack*tail);
                position+=step;while(position>=end)position-=period;envelope*=fall;
            }
            return result;
        }
        // A struck, lightly detuned pair of strings for machines without the optional MIDI bank.
        // Treble modes die away first, while the fundamental rings into the soundboard.
        internal static short[] Model(int midi)
        {
            var mix=new double[Length];
            double f=440*Math.Pow(2,(midi-69)/12.0);
            double[] strength={.69,.44,.21,.12,.064,.04,.018};
            for(int str=0;str<2;str++)for(int k=1;k<=strength.Length;k++){
                double freq=f*k*Math.Sqrt(1+.00009*(k*k-1))*(str==1?1.00053:1);
                double decay=Math.Exp(-1/(Rate*(1.94/Math.Pow(k,1.02))));
                double angle=2*Math.PI*freq/Rate;
                double a=2*Math.Cos(angle)*decay,d=decay*decay;
                double prev=-Math.Sin(angle)/decay*strength[k-1]*(str==0?.61:.39),v=0;
                for(int i=0;i<Length;i++){mix[i]+=v;double next=a*v-d*prev;prev=v;v=next;}
            }
            var outp=new short[Length];
            for(int i=0;i<Length;i++)outp[i]=(short)(mix[i]*8800*Math.Min(1,i/(.004*Rate))*Math.Min(1,(Length-1-i)/(.20*Rate)));
            return outp;
        }
    }
}
