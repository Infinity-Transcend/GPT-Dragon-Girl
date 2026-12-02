using System;
using System.Linq;

namespace Lunaria
{
    internal static class KugouAudioChecks
    {
        internal static void Run(Action<bool,string> expect)
        {
            var query=KugouOnline.Search("  月光 & #1  ");
            expect(query.Host=="www.kugou.com" && query.AbsolutePath=="/yy/html/search.html" &&
                Uri.UnescapeDataString(query.Fragment)=="#searchType=song&searchKeyWord=月光 & #1" &&
                query.AbsoluteUri.Contains("%26") && query.AbsoluteUri.Contains("%231") &&
                KugouOnline.Search(null).AbsolutePath=="/","Kugou official song search escapes literal query characters");
            expect(KugouOnline.ProgramFromRegistration("\"C:\\Program Files\\KuGou\\KuGou.exe\" \"%1\"").EndsWith("KuGou.exe") &&
                KugouOnline.ProgramFromRegistration("\"C:\\Other\\Other.exe\"").Length==0 &&
                KugouOnline.ProgramFromRegistration(@"\\remote\KuGou.exe").Length==0,
                "Kugou launcher accepts only its local registered executable");
            expect(KugouOnline.IsKugouPlayer(@"C:\Music\KuGou.exe") && !KugouOnline.IsKugouPlayer("Spotify.exe") &&
                !new KugouStatus{Running=true,Responding=true}.CanToggle, "Kugou resolves its own session and gates unsupported transport");
            var left=ConcertPiano.Tones;var right=ConcertPiano.RightTones;
            expect(Enumerable.Range(0,16).All(key=>left[key].Length>ConcertPiano.Rate*5 &&
                left[key].Length==right[key].Length && right[key][0]==0 && right[key].Last()==0 &&
                !left[key].Take(4096).SequenceEqual(right[key].Take(4096))),
                "Sixteen upright notes retain both original stereo channels and a continuous multi-second decay");
            // A4 in this bank is directly recorded. Its early waveform repeats at
            // the physical string period, but the soundboard tail is never looped.
            var a4=left[5];int best=0;double highest=-1;
            for(int lag=65;lag<=80;lag++){
                double xy=0,xx=0,yy=0;
                for(int n=2800;n<5800;n++){double x=a4[n],y=a4[n+lag];xy+=x*y;xx+=x*x;yy+=y*y;}
                double score=xy/Math.Sqrt(xx*yy);if(score>highest){highest=score;best=lag;}
            }
            expect(best>=72 && best<=74 && highest>.85,"Recorded A4 has the expected acoustic fundamental");
        }
    }
}
