using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal static class WalkCycle
    {
        // Coordinates are registered to the 476 x 512 transparent character plates.
        // One stride is the distance between consecutive contacts of the same shoe.
        internal const int Samples = 48;
        internal const double Stride = 54;
        internal const double Contact = .59;
        internal const double Period = 1.64;
        internal const double RampSeconds = .42;
        internal const double Clearance = 3.1;
        private const int Width = 476, Height = 512;

        private static double Fraction(double phase) { return phase - Math.Floor(phase); }
        private static double Clamp(double n) { return Math.Max(0, Math.Min(1, n)); }
        private static double Smooth(double n) { n = Clamp(n); return n * n * (3 - 2 * n); }

        internal static double ShoeX(double phase)
        {
            double t = Fraction(phase);
            double x = (Contact * .5 - t) * Stride;
            if (t <= Contact) return x;
            double u = (t - Contact) / (1 - Contact);
            // Integrated raised cosine. Relative velocity joins the planted shoe
            // continuously at toe-off and heel strike.
            return x + Stride * (u - Math.Sin(2 * Math.PI * u) / (2 * Math.PI));
        }

        internal static double ShoeLift(double phase)
        {
            double u = Clamp((Fraction(phase) - Contact) / (1 - Contact));
            double arch = Math.Sin(Math.PI * u);
            return Clearance * arch * arch;
        }

        internal static double Duration(double cycles) { return cycles * Period + RampSeconds; }

        internal static double PhaseAt(double seconds, double cycles) {return PhaseAt(seconds,cycles,Period);}
        internal static double PhaseAt(double seconds, double cycles,double period)
        {
            double duration = cycles*period+RampSeconds;
            if (seconds <= 0) return 0;
            if (seconds >= duration) return cycles;
            if (seconds > duration - RampSeconds) return cycles - PhaseAt(duration - seconds, cycles,period);
            if (seconds < RampSeconds)
                return (seconds - RampSeconds / Math.PI * Math.Sin(Math.PI * seconds / RampSeconds)) / (2 * period);
            return (seconds - RampSeconds * .5) / period;
        }

        internal static int FrameAt(double phase)
        {
            return (int)Math.Round(Fraction(phase) * Samples) % Samples;
        }

        private static byte[] Pixels(BitmapSource source)
        {
            if (source.PixelWidth != Width || source.PixelHeight != Height)
                throw new InvalidOperationException("漫步图层的尺寸应为 476 × 512。");
            if (source.Format != PixelFormats.Pbgra32)
                source = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
            var data = new byte[Width * Height * 4];
            source.CopyPixels(data, Width * 4, 0);
            return data;
        }

        // Bilinear sampling in premultiplied alpha keeps the coloured linework
        // intact even where two separate shoes cross in front of each other.
        private static void Sample(byte[] source, byte[] target, int at, double sx, double sy)
        {
            if (sx < 0 || sy < 0 || sx >= Width - 1 || sy >= Height - 1) return;
            int x = (int)sx, y = (int)sy;
            int p = (y * Width + x) * 4, q = p + Width * 4;
            if ((source[p + 3] | source[p + 7] | source[q + 3] | source[q + 7]) == 0) return;
            int fx = (int)((sx - x) * 256), fy = (int)((sy - y) * 256);
            int w00 = (256 - fx) * (256 - fy), w01 = fx * (256 - fy);
            int w10 = (256 - fx) * fy, w11 = fx * fy;
            int i = 3;
            int alpha = (source[p+i]*w00 + source[p+4+i]*w01 + source[q+i]*w10 + source[q+4+i]*w11 + 32768) >> 16;
            int keep = 255-alpha;
            for (i = 0; i < 3; i++) {
                int c = (source[p+i]*w00 + source[p+4+i]*w01 + source[q+i]*w10 + source[q+4+i]*w11 + 32768) >> 16;
                target[at+i] = (byte)(c + (target[at+i]*keep + 127) / 255);
            }
            target[at+3] = (byte)(alpha + (target[at+3]*keep + 127) / 255);
        }

        private struct Joint
        {
            internal readonly double X, Y;
            internal Joint(double x, double y) { X = x; Y = y; }
        }

        // Registered character-space landmarks. The ankle and both shoe contacts
        // belong to one rigid foot. Neither knee nor ankle is translated as a sprite.
        private static readonly Joint Hip = new Joint(242, 331);
        private static readonly Joint Knee = new Joint(243, 404);
        private static readonly Joint Ankle = new Joint(240, 466);
        private static readonly Joint Heel = new Joint(235, 498), Toe = new Joint(264, 499);
        private const double Track = 5;
        private const int UpperEdge = 358;
        private const double FaceX = 236, NeckY = 210;

        // Inverse local transform from the animated bone to the painted bone.
        private struct Bone
        {
            internal double Cos, Sin, X, Y;
            internal Bone(Joint source, Joint dest, double rotation)
            {
                Cos = Math.Cos(rotation); Sin = Math.Sin(rotation);
                X = source.X - Cos*dest.X - Sin*dest.Y;
                Y = source.Y + Sin*dest.X - Cos*dest.Y;
            }

            internal static Bone Between(Joint s0, Joint s1, Joint d0, Joint d1)
            {
                double rotation = Math.Atan2(d1.Y-d0.Y,d1.X-d0.X) - Math.Atan2(s1.Y-s0.Y,s1.X-s0.X);
                return new Bone(s0,d0,rotation);
            }
        }

        private static double Length(Joint a, Joint b)
        {
            double dx = a.X-b.X, dy = a.Y-b.Y;
            return Math.Sqrt(dx*dx + dy*dy);
        }

        private static double Rock(double phase)
        {
            double t = Fraction(phase);
            if (t < .105) return -5.5 * (1 - Smooth(t / .105));
            if (t < .36) return 0;
            if (t < .62) return 9 * Smooth((t - .36) / .26);
            return 9 - 14.5 * Smooth((t - .62) / .38);
        }

        private static Joint RotateAbout(Joint point, Joint pivot, double angle, double dx, double dy)
        {
            double x = point.X-pivot.X, y = point.Y-pivot.Y;
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new Joint(pivot.X+dx+c*x-s*y, pivot.Y+dy+s*x+c*y);
        }

        private static Joint BendKnee(Joint hip, Joint ankle)
        {
            double thigh = Length(Hip,Knee), shin = Length(Knee,Ankle);
            double dx = ankle.X-hip.X, dy = ankle.Y-hip.Y;
            double span = Math.Sqrt(dx*dx+dy*dy);
            double along = (thigh*thigh-shin*shin+span*span)/(2*span);
            double bend = Math.Sqrt(Math.Max(0, thigh*thigh-along*along));
            return new Joint(hip.X+(dx*along+dy*bend)/span, hip.Y+(dy*along-dx*bend)/span);
        }

        private static void Leg(byte[] source, byte[] target, bool near, double phase, double shift, double settle,Stroll style)
        {
            double track = near ? Track*.5 : -Track*.5;
            double depth = near ? 0 : -2;
            double dx = track + ShoeX(phase)*style.Stride/Stride, dy = depth - ShoeLift(phase)*style.Lift/Clearance;
            double rock = Rock(phase)*style.Rock*Math.PI/180;
            Joint pivot = rock > 0 ? Toe : Heel;
            Joint ankle = RotateAbout(Ankle,pivot,rock,dx,dy);
            Joint hip = new Joint(Hip.X+track*.6+shift,Hip.Y+depth+settle+1.1);
            Joint knee = BendKnee(hip,ankle);

            Bone thigh = Bone.Between(Hip,Knee,hip,knee);
            Bone shin = Bone.Between(Knee,Ankle,knee,ankle);
            Bone shoe = new Bone(pivot,new Joint(pivot.X+dx,pivot.Y+dy),rock);
            int left = Math.Max(0, (int)Math.Min(Hip.X, Heel.X)-56);
            int right = Math.Min(Width, (int)Math.Max(Hip.X, Toe.X)+55);
            for (int y = UpperEdge-12; y < Height-2; y++) {
                // Blend across the garment-covered hip, knee and ankle joints.
                // The foot beyond the ankle uses only the rigid shoe transform.
                double k = Smooth((y-knee.Y+8)/16);
                double a = Smooth((y-ankle.Y+6)/12);
                double wt = (1-k)*(1-a), ws = k*(1-a);
                double c = thigh.Cos*wt+shin.Cos*ws+shoe.Cos*a;
                double s = thigh.Sin*wt+shin.Sin*ws+shoe.Sin*a;
                double bx = s*y+thigh.X*wt+shin.X*ws+shoe.X*a;
                double by = c*y+thigh.Y*wt+shin.Y*ws+shoe.Y*a;
                for (int x = left; x < right; x++)
                    Sample(source,target,(y*Width+x)*4,c*x+bx,-s*x+by);
            }
        }

        private static void Torso(byte[] source, byte[] target, double phase, double shift, double settle,Stroll style)
        {
            double angle = phase * 2*Math.PI;
            var left = new double[Width];
            var nearHand = new double[Width];
            var farHand = new double[Width];
            var pleat = new double[Width];
            // Hands move from the shoulder and cloth trails the weight transfer.
            // Horizontal falloffs separate these motions from the eyes and wings.
            for (int x = 0; x < Width; x++) {
                left[x] = 1-Smooth((x-75)/130.0);
                nearHand[x] = Math.Exp(-Math.Pow((x-(Hip.X-34))/24.0,2));
                farHand[x] = Math.Exp(-Math.Pow((x-(Hip.X+67))/18.0,2));
                pleat[x] = Math.Sin(angle-.72-(x-Hip.X)/120.0);
            }
            double nod = (4.1+.50*Math.Sin(2*angle-.55))*Math.PI/180;
            double swing = -Math.Cos(angle-.18)*style.Sway;
            double bagSwing=style==Stroll.Letters ? 2.7*Math.Sin(angle-.65) : 0;
            var propWeight=new double[Width];
            for(int x=0;x<Width;x++) propWeight[x]=Math.Exp(-Math.Pow((x-185)/37.0,2));
            double tailSwing = 2.65*Math.Sin(angle-.92);
            for (int y = 2; y < Height-2; y++) {
                double head = 1-Smooth((y-NeckY+15)/40.0);
                double tail = Smooth((y-276)/66.0)*(1-Smooth((y-454)/36.0));
                double wrist = Smooth((y-NeckY-4)/118.0)*(1-Smooth((y-NeckY-163)/43.0));
                double hem = Smooth((y-298)/151.0);
                double baseX = shift*(.72+.28*Smooth((y-200)/130.0));
                double baseY = settle*(1-.37*head);
                for (int x = 6; x < Width-6; x++) {
                    double arm = wrist*(4.9*nearHand[x]-3.5*farHand[x])*swing;
                    // Her raised lamp hand lies beside her face; isolate the head nod from that reach.
                    double headWeight = style==Stroll.Lantern ? head*(1-Smooth((x-335)/36.0)) : head;
                    double reach = style==Stroll.Lantern ? Smooth((x-345)/47.0)*(1-Smooth((y-215)/64.0)) : 0;
                    double dx = baseX - nod*(y-NeckY)*headWeight + arm + 2.4*hem*pleat[x] + reach*Math.Sin(angle-.12);
                    double dy = baseY + (2+nod*(x-FaceX))*headWeight + .13*arm + reach*.7*Math.Sin(2*angle-.42) +
                        tailSwing*tail*left[x] + .9*hem*pleat[x];
                    dx+=propWeight[x]*bagSwing*tail;
                    Sample(source,target,(y*Width+x)*4,x-dx,y-dy);
                }
            }
        }

        internal static BitmapSource[] Render(BitmapSource body, BitmapSource farLeg, BitmapSource nearLeg)
        { return Render(body,farLeg,nearLeg,Stroll.Plain); }

        // The brass bail pivots on the same fingertip that moves with the body. The
        // soft cord below the globe takes up the swing later than the rigid lantern.
        private static void Lantern(byte[] source,byte[] target,double phase,double shift,double settle)
        {
            const double pinX=411,pinY=209;
            double a=phase*2*Math.PI, swing=.060*Math.Sin(a-.82);
            double handX=shift*(.72+.28*Smooth((pinY-200)/130.0))+Math.Sin(a-.12);
            double head=1-Smooth((pinY-NeckY+15)/40.0);
            double handY=settle*(1-.37*head)+.7*Math.Sin(2*a-.42);
            double co=Math.Cos(swing),si=Math.Sin(swing);
            for(int y=195;y<435;y++){
                double dy=y-pinY-handY;
                double cord=Smooth((y-340)/62.0)*3.5*Math.Sin(a-1.62);
                for(int x=342;x<Width-1;x++){
                    double dx=x-pinX-handX-cord;
                    Sample(source,target,(y*Width+x)*4,pinX+co*dx+si*dy,pinY-si*dx+co*dy);
                }
            }
        }

        internal static BitmapSource[] Render(BitmapSource body, BitmapSource farLeg, BitmapSource nearLeg,Stroll style,BitmapSource lantern=null)
        {
            byte[] torso = Pixels(body), far = Pixels(farLeg), near = Pixels(nearLeg);
            byte[] light=lantern==null?null:Pixels(lantern);
            var frames = new BitmapSource[Samples];
            for (int i = 0; i < Samples; i++) {
                double phase = i/(double)Samples, angle = 2*Math.PI*phase;
                double shift = 1.25*Math.Sin(angle-.2)*style.Sway;
                // The body sinks just after accepting weight and rises over the
                // supporting leg. The chin follows a fraction of a beat later.
                double settle = (.88 + .88*Math.Cos(2*angle-.6))*style.Sway;
                var pixels = new byte[Width*Height*4];
                // The side-view dress is a complete foreground plate, including
                // its asymmetrical hem. It masks both thigh roots as they rotate.
                Leg(far,pixels,false,phase+.5,shift,settle,style);
                Leg(near,pixels,true,phase,shift,settle,style);
                if (light!=null) Lantern(light,pixels,phase,shift,settle);
                Torso(torso,pixels,phase,shift,settle,style);
                var frame = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Pbgra32, null, pixels, Width*4);
                frame.Freeze();
                frames[i] = frame;
            }
            return frames;
        }
    }
}
