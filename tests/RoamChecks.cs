using System;
using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckRoamSettings(Companion app,string profile)
        {
            var rng=new Random(771);
            var defaults=new PetState();
            Expect(defaults.RoamFrequency==1,"Existing profiles default to the classic medium roaming interval");
            defaults.RoamFrequency=-4;defaults.Normalize();
            Expect(defaults.RoamFrequency==1,"An invalid roaming frequency is repaired on load");
            int[][] ranges={new[]{180,300},new[]{75,150},new[]{30,60}};
            int oldRate=app.State.RoamFrequency;
            bool oldEnabled=app.State.Roam;
            var studio=new StudioWindow(app);
            try {
                app.State.Roam=false;
                studio.ShowPage("settings");
                var root=(FrameworkElement)studio.Content;
                var size=new Size(studio.Width,studio.Height);
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                var rate=FindChild<ComboBox>(root,c=>AutomationProperties.GetName(c)=="漫游频率");
                for(int i=0;i<3;i++){
                    rate.SelectedIndex=i;
                    var copy=new Companion(profile).State;
                    Expect(copy.RoamFrequency==i && !copy.Roam,"Changing the roaming frequency persists without enabling roaming / "+PetState.RoamLabels[i]);
                    for(int j=0;j<300;j++){
                        int delay=copy.NextRoamDelay(rng);
                        if(delay<ranges[i][0] || delay>ranges[i][1]) throw new InvalidOperationException("Roaming interval outside selected band");
                    }
                }
                studio.ShowPage("gallery");
                root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
                var illustrations=new HashSet<string>();
                foreach(var style in Stroll.All){
                    var tile=FindChild<Button>((FrameworkElement)studio.Content,b=>AutomationProperties.GetName(b)==style.Title);
                    if(tile==null || app.Art(style.Key)==null || app.Art(style.Body)==null) throw new InvalidOperationException("Missing stroll "+style.Key);
                    illustrations.Add(Digest(Pixels(app.Art(style.Key))));
                    double p=0;
                    for(int j=0;j<=600;j++){
                        double phase=WalkCycle.PhaseAt((style.Period*3+WalkCycle.RampSeconds)*j/600,3,style.Period);
                        if(phase+1e-10<p || phase>3.00001 || style.Lift>3.1 || style.Stride>54) throw new InvalidOperationException("Unexpected gait envelope");
                        p=phase;
                    }
                    Expect(p>=2.9999 && style.Period>=1.45,"Narrow low steps keep a smooth phase through all strides / "+style.Title);
                }
                Expect(illustrations.Count==4,"Gallery exposes four separately illustrated walking styles");
                CheckLanternSwing(app);
            } finally {studio.Close();app.State.Roam=oldEnabled;app.State.RoamFrequency=oldRate;app.Save();}
        }
        static void CheckLanternSwing(Companion app)
        {
            const int w=476,h=512;
            var empty=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,new byte[w*h*4],w*4);
            var frames=WalkCycle.Render(empty,empty,empty,Stroll.Lantern,app.Art("walk-lantern-light"));
            double minGrip=w,maxGrip=0,minTassel=w,maxTassel=0;
            foreach(var frame in frames) {
                var pixels=Pixels(frame);
                double grip=CentreOfInk(pixels,w,208,216),tassel=CentreOfInk(pixels,w,389,410);
                minGrip=Math.Min(grip,minGrip); maxGrip=Math.Max(grip,maxGrip);
                minTassel=Math.Min(tassel,minTassel); maxTassel=Math.Max(tassel,maxTassel);
            }
            Expect(maxGrip-minGrip<6 && maxTassel-minTassel>16,"Lantern stays anchored to the fingertips while its cord follows the pendulum");
        }
        static double CentreOfInk(byte[] pixels,int width,int top,int bottom)
        {
            double moment=0,weight=0;
            for(int y=top;y<=bottom;y++) for(int x=340;x<width;x++) {
                int alpha=pixels[(y*width+x)*4+3];
                moment+=alpha*x;weight+=alpha;
            }
            return moment/weight;
        }
    }
}
