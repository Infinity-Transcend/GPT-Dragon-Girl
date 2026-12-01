using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    public sealed partial class Companion
    {
        // Windows roam independently, but the expensive 48-frame strip is identical
        // for every incarnation. Only live windows hold strong references to it.
        readonly Dictionary<Stroll,WeakReference> walkStrips=new Dictionary<Stroll,WeakReference>();
        readonly Dictionary<Stroll,Task<BitmapSource[]>> bakingStrips=new Dictionary<Stroll,Task<BitmapSource[]>>();
        readonly SemaphoreSlim walkOven=new SemaphoreSlim(1);
        internal Task<BitmapSource[]> WalkFramesFor(Stroll style)
        {
            WeakReference weak;
            if(walkStrips.TryGetValue(style,out weak)){
                var strip=weak.Target as BitmapSource[];
                if(strip!=null)return Task.FromResult(strip);
            }
            Task<BitmapSource[]> work;
            if(bakingStrips.TryGetValue(style,out work))return work;
            var plates=new[]{Art(style.Body),Art("walk-far"),Art("walk-near"),style==Stroll.Lantern?Art("walk-lantern-light"):null};
            work=BakeWalkStrip(style,plates);
            bakingStrips[style]=work;return work;
        }
        async Task<BitmapSource[]> BakeWalkStrip(Stroll style,BitmapSource[] plates)
        {
            await walkOven.WaitAsync();
            try{
                var strip=await Task.Run(()=>WalkCycle.Render(plates[0],plates[1],plates[2],style,plates[3]));
                walkStrips[style]=new WeakReference(strip);
                return strip;
            }finally{bakingStrips.Remove(style);walkOven.Release();}
        }
    }
}
