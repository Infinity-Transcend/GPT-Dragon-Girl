using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    // Sample the distance travelled between composition frames, not the rate
    // at which a particular mouse sends move messages.
    internal sealed class DrapeSpring
    {
        double pendingX, pendingY, windX, windY, x, y, speedX, speedY;
        internal Point Offset { get { return new Point(x,y); } }
        internal Point Velocity { get { return new Point(windX,windY); } }
        internal void Move(double dx,double dy) { pendingX+=dx; pendingY+=dy; }
        internal void Step(double elapsed,bool held)
        {
            if(elapsed<=0) return;
            double dt=Math.Min(.12,elapsed);
            double targetX=held ? pendingX/elapsed : 0;
            double targetY=held ? pendingY/elapsed : 0;
            pendingX=pendingY=0;
            // Short substeps keep the spring stable when DWM skips frames.
            int steps=(int)Math.Ceiling(dt*120); double h=dt/steps;
            double mix=1-Math.Exp(-h*16);
            for(int i=0;i<steps;i++){
                windX+=(targetX-windX)*mix; windY+=(targetY-windY)*mix;
                // Filter velocity before limiting the bend: coalesced pointer
                // packets must convey as much wind as many small packets.
                double bendX=-.112*Math.Tanh(windX/295),bendY=-.049*Math.Tanh(windY/300);
                speedX+=(220*(bendX-x)-23*speedX)*h;
                speedY+=(255*(bendY-y)-26*speedY)*h;
                x+=speedX*h; y+=speedY*h;
            }
        }
        internal bool AtRest { get { return Math.Abs(x)+Math.Abs(y)<.00045 && Math.Abs(windX)+Math.Abs(windY)<1 && Math.Abs(speedX)+Math.Abs(speedY)<.003; } }
        internal void Clear() { pendingX=pendingY=windX=windY=x=y=speedX=speedY=0; }
    }

    internal sealed class DragDrapeEffect : ShaderEffect
    {
        static readonly PixelShader shader=LoadShader();
        static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(DragDrapeEffect),0,SamplingMode.Bilinear);
        static readonly DependencyProperty OffsetProperty=DependencyProperty.Register("Offset",typeof(Point),typeof(DragDrapeEffect),
            new UIPropertyMetadata(new Point(),PixelShaderConstantCallback(0)));
        static PixelShader LoadShader()
        {
            var result=new PixelShader();
            using(var stream=typeof(DragDrapeEffect).Assembly.GetManifestResourceStream("art.drag-drape.ps"))result.SetStreamSource(stream);
            result.Freeze();return result;
        }
        internal DragDrapeEffect(){PixelShader=shader;UpdateShaderValue(InputProperty);UpdateShaderValue(OffsetProperty);}
        internal void SetOffset(Point offset){SetValue(OffsetProperty,offset);}
    }

    internal sealed partial class PetWindow
    {
        readonly DrapeSpring drape=new DrapeSpring();
        readonly DragPosture dragPosture=new DragPosture();
        readonly Stopwatch drapeClock=new Stopwatch();
        readonly RotateTransform carryTilt=new RotateTransform();
        readonly TranslateTransform carryLag=new TranslateTransform();
        DragDrapeEffect drapeEffect,windblownEffect;
        NativePoint drapePointer;
        bool drapeAttached;

        void BeginDrape()
        {
            drapePointer=pressedAt;
            dragPosture.Reset();
            if(drapeAttached)return; // Regrabbing carries the residual swing forward.
            drape.Clear();drapeClock.Restart();
        }
        void MoveDrape(NativePoint mouse)
        {
            if(!dragReaction || app.State.ReducedMotion || !IsVisible)return;
            var source=PresentationSource.FromVisual(this);
            var scale=source!=null && source.CompositionTarget!=null ? source.CompositionTarget.TransformFromDevice : Matrix.Identity;
            double dx=(mouse.X-drapePointer.X)*scale.M11,dy=(mouse.Y-drapePointer.Y)*scale.M22;
            drapePointer=mouse;
            if(dx==0 && dy==0)return;
            drape.Move(dx,dy);dragPosture.Move(dx,dy);
            if(drapeAttached)return;
            if(drapeEffect==null){drapeEffect=new DragDrapeEffect();windblownEffect=new DragDrapeEffect();}
            drapeEffect.SetOffset(new Point());
            windblownEffect.SetOffset(new Point());
            current.Effect=ClothForPose(visiblePose);
            drapeAttached=true;drapeClock.Restart();CompositionTarget.Rendering+=RenderDrape;
        }
        void RenderDrape(object sender,EventArgs args)
        {
            bool held=pressed && dragged && dragReaction;
            if(!IsVisible || app.State.ReducedMotion || !visiblePose.StartsWith("drag-",StringComparison.Ordinal)){EndDrape();return;}
            double dt=drapeClock.Elapsed.TotalSeconds;
            if(dt<.005)return;
            drapeClock.Restart();drape.Step(dt,held);
            Point bend=drape.Offset;
            drapeEffect.SetOffset(bend);
            // These drawings already include a billowing hem. Only its loose
            // tips should move farther; the full neutral sway would push them
            // through the edge of the illustrated canvas.
            windblownEffect.SetOffset(new Point(bend.X*.24,bend.Y*.56));
            // The shoulder follows first; the torso and the weighted hem
            // finish catching up after a turn or a release.
            carryTilt.Angle=bend.X*15;
            carryLag.X=bend.X*16;
            carryLag.Y=bend.Y*43;
            if(held && CanReactToDrag()){
                dragPosture.Step(drape.Velocity,dt);
                if(visiblePose!=dragPosture.Pose){
                    DisplayPose(dragPosture.Pose);
                    if(!gaveDragLine){
                        string words=DragLine(true);
                        if(words!=null){ShowSpeech(words);gaveDragLine=true;}
                    }
                }
            }
            if(drape.AtRest)EndDrape();
        }

        DragDrapeEffect ClothForPose(string pose)
        {
            if(pose==DragPosture.FastLeft || pose==DragPosture.FastRight || pose==DragPosture.Drop)
                return windblownEffect;
            return pose!=null && pose.StartsWith("drag-",StringComparison.Ordinal) ? drapeEffect : null;
        }
        void ChangeDrapeLayers(string incoming,bool mixedOutgoing)
        {
            if(!drapeAttached)return;
            // During a dissolve, keep each drawing's own range of motion.
            // If the outgoing layer is already a two-pose mix, protect the
            // widest hem still present in it.
            previous.Effect=mixedOutgoing && previous.Effect==windblownEffect ? windblownEffect : current.Effect;
            current.Effect=ClothForPose(incoming);
        }
        void EndDrape()
        {
            if(!drapeAttached)return;
            CompositionTarget.Rendering-=RenderDrape;drapeAttached=false;drapeClock.Reset();
            current.Effect=null;previous.Effect=null;drape.Clear();
            carryLag.X=carryLag.Y=carryTilt.Angle=0;
        }

        // A release can land halfway through a dissolve. Carry the actual blend
        // forward so the unfinished portrait never flashes at full opacity.
        BitmapSource DragOutgoingPortrait(string next)
        {
            var source=(BitmapSource)current.Source;
            if(source==null || previous.Source==null || previous.Opacity<.015 || current.Opacity>.985 ||
                app.State.ReducedMotion || !IsVisible || !next.StartsWith("drag-",StringComparison.Ordinal) ||
                visiblePose==null || !visiblePose.StartsWith("drag-",StringComparison.Ordinal))return source;
            var target=new RenderTargetBitmap(source.PixelWidth,source.PixelHeight,96,96,PixelFormats.Pbgra32);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen()){
                DrawCarriedLayer(dc,(BitmapSource)previous.Source,previous.Opacity,target.PixelWidth,target.PixelHeight);
                DrawCarriedLayer(dc,source,current.Opacity,target.PixelWidth,target.PixelHeight);
            }
            target.Render(drawing);target.Freeze();return target;
        }
        static void DrawCarriedLayer(DrawingContext dc,BitmapSource art,double opacity,int width,int height)
        {
            double scale=Math.Min(width/(double)art.PixelWidth,height/(double)art.PixelHeight);
            double w=art.PixelWidth*scale,h=art.PixelHeight*scale;
            dc.PushOpacity(opacity);dc.DrawImage(art,new Rect((width-w)/2,height-h,w,h));dc.Pop();
        }
    }
}
