using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckMatureGaze(string profile)
        {
            var app = new Companion(Path.Combine(profile, "walking-eyes"));
            app.State.MatureForm = true;
            foreach (var style in Stroll.All) {
                var art = app.Art(MatureWalkRoute.Plate(style));
                var body = MatureStride.Render(art, style, new Vector(1, 0))[0];
                var motion = new MatureGaze(art, style, new Random(71));
                var script = new WalkAttention(style, new Random(71));
                double near = 0, far = 0, closed = 0;
                double tNear = 0, tFar = 0, tClosed = 0;
                for (int tick = 0; tick < 320; tick++) {
                    double eye, head, lid, t = tick / 40.0;
                    script.At(t, out eye, out head, out lid);
                    if (eye > near && lid < .02) { tNear = t; near = eye; }
                    if (eye < far && lid < .02) { tFar = t; far = eye; }
                    if (lid > closed) { tClosed = t; closed = lid; }
                }
                Expect(near >= .73 && far <= -.69 && closed > .97, "A walk includes near and raised fixations and a brief blink / "+style.Title);
                int cx = style == Stroll.Plain ? 178 : style == Stroll.Lantern ? 189 : style == Stroll.Flowers ? 187 : 188;
                var eyes = new Int32Rect(cx-8, 42, 16, 12);
                var feet = new Int32Rect(0, 105, body.PixelWidth, body.PixelHeight-105);
                string stationary = GazeRegionDigest(body, feet);
                string original = GazeRegionDigest(body, eyes);
                var images = new System.Collections.Generic.HashSet<string> { original };
                foreach(double t in new[]{tNear, tFar, tClosed}) {
                    var frame = motion.Frame(body, 0, t);
                    images.Add(GazeRegionDigest(frame, eyes));
                    if(GazeRegionDigest(frame, feet) != stationary)
                        throw new InvalidOperationException("Looking around changed the feet or the held prop");
                }
                Expect(images.Count == 4 && motion.Frame(body, 0, 9) == body,
                    "Eyes change at the same footfall, then settle on the exact original artwork / "+style.Title);
            }
        }

        static string GazeRegionDigest(BitmapSource frame, Int32Rect region)
        {
            var pixels = new byte[region.Width * region.Height * 4];
            frame.CopyPixels(region, pixels, region.Width * 4, 0);
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(hash.ComputeHash(pixels));
        }
    }
}
