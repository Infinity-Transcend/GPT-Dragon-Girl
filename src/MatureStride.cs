using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    // The robe, hair and face remain one registered drawing. Two separately articulated
    // shoes disappear under the hem and can pass one another without warping the skirt.
    internal sealed class MatureStride
    {
        const int W=476,H=512,OutW=298,OutH=320;
        readonly byte[] body=new byte[W*H*4], shoe=new byte[W*H*4];
        readonly Stroll style;
        readonly Vector heading;
        readonly bool profile;
        readonly int ankle;
        readonly double hip, secondHip, depthSpacing, root, shin;

        MatureStride(BitmapSource image,Stroll style,Vector direction)
        {
            this.style=style;heading=direction;profile=direction.X>.1;
            int index=Array.IndexOf(Stroll.All,style);
            // Calf landmarks in the twelve registered 476 x 512 illustrations. A single
            // complete leg is drawn twice, so a hidden rear heel can emerge at any phase.
            int[] profileAnkles={237,255,254,258};
            int[] frontAnkles={229,230,231,235};
            int[] rearAnkles={233,235,228,217};
            ankle=profile?profileAnkles[index]:direction.Y>0?frontAnkles[index]:rearAnkles[index];
            hip=ankle+(profile?18:0);secondHip=hip+(profile?3:12);
            depthSpacing=profile?0:3;root=profile?437:403;shin=profile?474:465;
            var source=image.Format==PixelFormats.Pbgra32?image:new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0);
            var pixels=new byte[W*H*4];source.CopyPixels(pixels,W*4,0);Array.Copy(pixels,body,pixels.Length);
            SeparateLayers(pixels);
        }

        static double Smooth(double n) {n=Math.Min(1,Math.Max(0,n));return n*n*(3-2*n);}
        static bool Skin(byte[] pixels,int i)
        {
            return pixels[i+3]>160 && pixels[i+2]-pixels[i+1]>12 && pixels[i+2]-pixels[i]>10;
        }

        void SeparateLayers(byte[] pixels)
        {
            int left=ankle-(profile?20:22),right=ankle+(profile?82:34);
            int start=profile?421:389,match=profile?469:446;
            var starts=new int[W];
            for(int x=left-2;x<=right+2;x++){
                starts[x]=match;
                for(int y=start;y<match;y++)if(Skin(pixels,4*(y*W+x))){starts[x]=y;break;}
            }
            for(int x=left;x<=right;x++){
                int top=starts[x];
                // Include the dark outline and antialiased fringe of each original calf.
                for(int dx=-2;dx<=2;dx++)top=Math.Min(top,starts[x+dx]);
                top--;
                for(int y=top;y<H;y++){
                    int p=4*(y*W+x);
                    if(body[p+3]==0)continue;
                    // Reconstruct only the few pixels of lining previously hidden by a
                    // calf. Below its lower edge the background stays transparent.
                    int liningY=profile?457:426;
                    int sample=0;
                    if(y<liningY){
                        for(int radius=1;radius<=42 && sample==0;radius++){
                            foreach(int sign in Signs){
                                int j=4*(y*W+x+sign*radius);
                                if(pixels[j+3]>215 && pixels[j]-pixels[j+2]>1 && pixels[j]-pixels[j+1]>5){sample=j;break;}
                            }
                        }
                    }
                    if(sample!=0)Buffer.BlockCopy(pixels,sample,body,p,4);
                    else Array.Clear(body,p,4);
                }
            }
            int ankleRow=profile?463:449;
            int calfRadius=profile?7:6;
            for(int y=start-9;y<H;y++){
                double shift=profile?0:(Math.Min(ankleRow,y)-ankleRow)*.10;
                for(int x=ankle-19;x<=ankle+(profile?30:15);x++){
                    int i=(y*W+x)*4;
                    // Extend the upper calf behind the hem, where the original drawing
                    // is occluded. It never has to stretch the toe or heel to take a step.
                    if(y<ankleRow && Math.Abs(x-ankle-shift)<=calfRadius){
                        int sx=(int)Math.Round(x-shift);
                        int k=(ankleRow*W+sx)*4;
                        Buffer.BlockCopy(pixels,k,shoe,i,4);
                        continue;
                    }
                    if(y<ankleRow-3)continue;
                    double limit=profile?ankle+8+22*Smooth((y-470)/23.0):ankle+9+3*Smooth((y-467)/18.0);
                    if(x>limit)continue;
                    Buffer.BlockCopy(pixels,i,shoe,i,4);
                }
            }
        }
        static readonly int[] Signs={-1,1};

        static void Sample(byte[] pixels,double x,double y,byte[] target,int at)
        {
            int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y);
            if(ix<0 || iy<0 || ix+1>=W || iy+1>=H)return;
            int i=(iy*W+ix)*4,j=i+W*4;
            if((pixels[i+3]|pixels[i+7]|pixels[j+3]|pixels[j+7])==0)return;
            int fx=(int)((x-ix)*256),fy=(int)((y-iy)*256);
            int a=(256-fx)*(256-fy),b=fx*(256-fy),c=(256-fx)*fy,d=fx*fy;
            int alpha=(pixels[i+3]*a+pixels[i+7]*b+pixels[j+3]*c+pixels[j+7]*d+32768)>>16;
            if(alpha==0)return;
            int behind=255-alpha;
            for(int k=0;k<4;k++){
                int value=(pixels[i+k]*a+pixels[i+4+k]*b+pixels[j+k]*c+pixels[j+4+k]*d+32768)>>16;
                target[at+k]=(byte)Math.Min(255,value+(target[at+k]*behind+127)/255);
            }
        }

        void PaintLeg(byte[] target,double phase,double anchor,double depth,bool far)
        {
            Vector sole=MatureGait.Footfall(style,heading,phase);
            phase-=Math.Floor(phase);
            // Roll across the toe at push-off; meet the ground on the heel and ease
            // back to a flat sole. The toe stays fixed during this part of stance.
            double roll=profile ? .105*Smooth((phase-.40)/.16)*(1-Smooth((phase-.64)/.17))
                                 -.032*(1-Smooth(phase/.14)+Smooth((phase-.84)/.16)) : 0;
            for(int y=(int)((root-18)*OutH/H);y<OutH;y++){
                double v=(y+.5)*H/OutH-.5;
                double blend=Smooth((v-root)/(shin-root));
                double dy=depth+sole.Y*blend;
                double dx=anchor-ankle+sole.X*blend;
                double sy=v-dy;
                int begin=Math.Max(0,(int)((ankle-21+dx)*OutW/W));
                int end=Math.Min(OutW-1,(int)((ankle+34+dx)*OutW/W)+1);
                double shoeRoll=roll*Smooth((v-468)/20);
                for(int x=begin;x<=end;x++){
                    double u=(x+.5)*W/OutW-.5-dx;
                    double sampleX=far && !profile ? 2*ankle-u : u;
                    Sample(shoe,sampleX,sy-shoeRoll*(u-ankle-25),target,(y*OutW+x)*4);
                }
            }
        }

        BitmapSource Frame(int index)
        {
            double t=index/(double)MatureGait.Frames,a=t*2*Math.PI;
            var target=new byte[OutW*OutH*4];
            PaintLeg(target,t+.5,secondHip,-depthSpacing,true);
            PaintLeg(target,t,hip,0,false);
            double drift=Math.Sin(a),settle=.52*(1-Math.Cos(2*a)),cloth=Math.Sin(a-.58),counter=Math.Sin(a-.19);
            for(int y=0;y<OutH;y++){
                double v=(y+.5)*H/OutH-.5;
                double skirt=Smooth((v-252)/213);
                double yShift=settle*(.27+.73*skirt);
                // The dress responds a little later than the pelvis. Flowers are kept
                // close to the chest; the lantern and the letter hand swing more freely.
                double amplit=style==Stroll.Flowers?1.8:style==Stroll.Lantern?2.8:2.4;
                double side=.32*drift+skirt*amplit*cloth;
                double hand=profile?(style==Stroll.Lantern?2.0:style==Stroll.Letters?1.35:.65)
                            *Smooth((v-186)/65)*(1-Smooth((v-285)/63))*counter:0;
                for(int x=0;x<OutW;x++){
                    double u=(x+.5)*W/OutW-.5;
                    double swing=side+hand*Smooth((u-245)/48);
                    Sample(body,u-swing,v-yShift,target,(y*OutW+x)*4);
                }
            }
            var frame=BitmapSource.Create(OutW,OutH,96,96,PixelFormats.Pbgra32,null,target,OutW*4);
            frame.Freeze();return frame;
        }

        internal static BitmapSource[] Render(BitmapSource art,Stroll style,Vector direction)
        {
            var rig=new MatureStride(art,style,direction);
            var result=new BitmapSource[MatureGait.Frames];
            for(int i=0;i<result.Length;i++)result[i]=rig.Frame(i);
            return result;
        }
    }
}
