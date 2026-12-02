using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    // Attention follows its own clock. The eye finds the object before the neck
    // settles, then looks back to the path before the head finishes turning.
    internal sealed class WalkAttention
    {
        readonly double first, pause, second, linger, blink, laterBlink, near;
        readonly bool nearFirst;

        internal WalkAttention(Stroll style, Random random)
        {
            first = .48 + random.NextDouble() * .52;
            pause = .55 + random.NextDouble() * .50;
            second = first + pause + 2.0 + random.NextDouble() * .68;
            linger = .48 + random.NextDouble() * .56;
            blink = first + .36 + random.NextDouble() * .42;
            laterBlink = second + .90 + random.NextDouble() * .55;
            near = style == Stroll.Lantern ? 1 : style == Stroll.Flowers ? .96 : style == Stroll.Letters ? .84 : .74;
            nearFirst = style == Stroll.Flowers || style == Stroll.Lantern || random.Next(2) == 0;
        }

        static double Visit(double t, double start, double settle, double hold, double leave)
        {
            t -= start;
            if (t <= 0 || t >= settle + hold + leave) return 0;
            if (t < settle) return Ease(t / settle);
            return 1 - Ease((t - settle - hold) / leave);
        }

        internal static double Ease(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        internal void At(double t, out double eye, out double head, out double lid)
        {
            double a = nearFirst ? near : -.70, b = nearFirst ? -.70 : near;
            eye = a * Visit(t, first, .18, pause + .36, .27) + b * Visit(t, second, .22, linger + .30, .30);
            head = a * Visit(t, first + .10, .44, pause, .62) + b * Visit(t, second + .12, .48, linger, .57);
            lid = Visit(t, blink, .079, .029, .126) + Visit(t, laterBlink, .092, .025, .140);
        }
    }

    internal sealed class MatureGaze
    {
        const int W = 476, H = 512, FrameW = 298, FrameH = 320;
        // Forelock, ear and rear hair move together. The effect feathers out just
        // behind the ear and toward the collar. The prop and feet keep their gait.
        static readonly Int32Rect Region = new Int32Rect(96, 5, 122, 90);
        readonly byte[] source = new byte[W * 160 * 4];
        readonly byte[] patch = new byte[Region.Width * Region.Height * 4];
        readonly double center;
        readonly WalkAttention attention;
        WriteableBitmap surface;
        BitmapSource lastBase, presented;
        int lastTick = -1;

        internal MatureGaze(BitmapSource drawing, Stroll style, Random random)
        {
            var pixels = drawing.Format == PixelFormats.Pbgra32 ? drawing
                : new FormatConvertedBitmap(drawing, PixelFormats.Pbgra32, null, 0);
            pixels.CopyPixels(new Int32Rect(0, 0, W, 160), source, W * 4, 0);
            center = style == Stroll.Lantern ? 302.7 : style == Stroll.Flowers ? 298.9 : style == Stroll.Letters ? 301.3 : 284.9;
            attention = new WalkAttention(style, random);
        }

        internal BitmapSource Frame(BitmapSource body, int step, double seconds)
        {
            int tick = (int)(Math.Max(0, seconds) * 40);
            if (tick == lastTick && body == lastBase) return presented;
            double eye, head, blink;
            attention.At(tick / 40.0, out eye, out head, out blink);
            lastTick = tick;
            if (eye == 0 && head == 0 && blink == 0) {
                lastBase = body;
                return presented = body;
            }
            if (surface == null) surface = new WriteableBitmap(FrameW, FrameH, 96, 96, PixelFormats.Pbgra32, null);
            RenderHead(step, eye, head, blink);
            surface.Lock();
            try {
                if (body != lastBase || presented != surface) {
                    body.CopyPixels(Int32Rect.Empty, surface.BackBuffer, surface.BackBufferStride * FrameH, surface.BackBufferStride);
                    surface.AddDirtyRect(new Int32Rect(0, 0, FrameW, FrameH));
                }
                surface.WritePixels(Region, patch, Region.Width * 4, 0);
            } finally { surface.Unlock(); }
            lastBase = body;
            return presented = surface;
        }

        void RenderHead(int step, double eye, double head, double blink)
        {
            double phase = step * (2 * Math.PI / MatureGait.Frames);
            double dx = .32 * Math.Sin(phase), dy = .52 * .27 * (1 - Math.Cos(2 * phase));
            double angle = head * .105, sine = Math.Sin(angle), cosine = Math.Cos(angle) - 1;
            double neck = center - 18;
            int write = 0;
            for (int y = Region.Y; y < Region.Y + Region.Height; y++) {
                double v = (y + .5) * H / FrameH - .5 - dy;
                double collar = 1 - WalkAttention.Ease((v - 97) / 47);
                for (int x = Region.X; x < Region.X + Region.Width; x++, write += 4) {
                    double u = (x + .5) * W / FrameW - .5 - dx;
                    double weight = collar * WalkAttention.Ease((u - 156) / 56);
                    double sx = u + weight * (cosine * (u - neck) + sine * (v - 107));
                    double sy = v + weight * (-sine * (u - neck) + cosine * (v - 107));
                    EyeCoordinates(ref sx, ref sy, eye, blink);
                    Sample(sx, sy, write);
                }
            }
        }

        void EyeCoordinates(ref double x, ref double y, double gaze, double blink)
        {
            double ex = x - center;
            if (ex < -9 || ex > 7 || y < 66 || y > 82) return;
            double ends = WalkAttention.Ease((ex + 9) / 5) * (1 - WalkAttention.Ease((ex - 2) / 5));
            double upper = 72.15 + .022 * ex * ex, lower = 77.8;
            double lid = upper + ends * ((lower - upper - .24) * blink + .82 * gaze * (1 - blink));
            // Move the painted lashes down over the iris, keeping the brow and
            // cheek anchored. The original highlights travel with the pupil.
            if (y < lid) y = 66 + (y - 66) * (upper - 66) / (lid - 66);
            else if (y < lower) y = upper + (y - lid) * (lower - upper) / (lower - lid);
            double iris = WalkAttention.Ease((y - upper + .05) / 1.45) * (1 - WalkAttention.Ease((y - 76.4) / 2.3));
            x += 2.85 * gaze * ends * iris;
            y -= 1.10 * gaze * ends * iris;
        }

        void Sample(double x, double y, int at)
        {
            int ix = (int)x, iy = (int)y, p = (iy * W + ix) * 4, q = p + W * 4;
            int fx = (int)((x - ix) * 256), fy = (int)((y - iy) * 256);
            int a = (256 - fx) * (256 - fy), b = fx * (256 - fy), c = (256 - fx) * fy, d = fx * fy;
            for (int k = 0; k < 4; k++)
                patch[at+k] = (byte)((source[p+k]*a + source[p+4+k]*b + source[q+k]*c + source[q+4+k]*d + 32768) >> 16);
        }
    }
}
