using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal static class FlightChecks
    {
        internal static void Run(Companion app,Action<bool,string> check)
        {
            var rng=new Random(91);
            bool contained=true, endpoints=true, rises=false, falls=false, diagonal=false, vertical=false;
            foreach(FlightStyle style in Enum.GetValues(typeof(FlightStyle)))
            foreach(Rect area in new[]{ new Rect(-1500,-270,1240,660),new Rect(20,90,1,388),new Rect(24,8,405,0) }) {
                for(int n=0;n<72;n++) {
                    double x=n%3==0 ? area.Left : n%3==1 ? area.Right : area.Left+area.Width*rng.NextDouble();
                    double y=n%5==0 ? area.Top : n%5==1 ? area.Bottom : area.Top+area.Height*rng.NextDouble();
                    var route=FlightRoute.Plan(area,new Point(x,y),.5+rng.NextDouble()*2,rng,style);
                    var padded=area; padded.Inflate(.00001,.00001);
                    endpoints &= route.At(0)==route.Start && route.At(route.Duration)==route.Finish;
                    double dx=Math.Abs(x-route.Finish.X), dy=route.Finish.Y-y;
                    rises |= dy< -50; falls |= dy>50; diagonal |= dx>60 && Math.Abs(dy)>60; vertical |= dx<=2 && Math.Abs(dy)>40;
                    for(int i=0;i<=100;i++) contained &= padded.Contains(route.At(i*route.Duration/100));
                }
            }
            check(contained && endpoints,"432 cruise and bank routes stay in the current monitor work area and settle on their exact endpoints");
            check(rises && falls && diagonal && vertical,"Flight planner supports ascending, descending, diagonal and narrow vertical routes");
            var sprite=new FlightSprite(app);
            sprite.Measure(new Size(238,256));sprite.Arrange(new Rect(0,0,238,256));
            var hashes=new HashSet<int>(); int peripheral=0;
            foreach(FlightStyle style in Enum.GetValues(typeof(FlightStyle)))
            foreach(bool right in new[]{true,false}) for(int i=0;i<=38;i++) {
                double t=i*5.0/38;
                sprite.Frame(t,5,right,style);sprite.UpdateLayout();
                var rendered=new RenderTargetBitmap(238,256,96,96,PixelFormats.Pbgra32);
                rendered.Render(sprite);
                byte[] bytes=new byte[238*256*4];rendered.CopyPixels(bytes,238*4,0);
                int h=17;
                unchecked { for(int j=0;j<bytes.Length;j+=31) h=h*31+bytes[j]; }
                hashes.Add(h);
                for(int y=0;y<256;y++)
                    if(bytes[y*238*4+3]>90 || bytes[(y*238+237)*4+3]>90) peripheral++;
                for(int x=0;x<238;x++)
                    if(bytes[x*4+3]>90 || bytes[(255*238+x)*4+3]>90) peripheral++;
            }
            check(hashes.Count>=130,"Two distinct flight silhouettes animate takeoff, wing beats, gliding and landing in both directions");
            check(peripheral==0,"Visible flight silhouette retains a clear border through mirrored bank and wing strokes");
        }
    }
}
