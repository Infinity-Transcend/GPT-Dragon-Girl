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
        internal void Step(double elapsed,bool held,bool mature=false)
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
                double bendX=mature ? -.142*Math.Tanh(windX/400) : -.112*Math.Tanh(windX/295),bendY=-.049*Math.Tanh(windY/300);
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
        static readonly PixelShader shader=LoadShader("art.drag-drape.ps");
        static readonly Lazy<PixelShader> matureShader=new Lazy<PixelShader>(()=>LoadShader("art.mature-drag-drape.ps"));
        static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(DragDrapeEffect),0,SamplingMode.Bilinear);
        static readonly DependencyProperty OffsetProperty=DependencyProperty.Register("Offset",typeof(Point),typeof(DragDrapeEffect),
            new UIPropertyMetadata(new Point(),PixelShaderConstantCallback(0)));
        static PixelShader LoadShader(string resource)
        {
            var result=new PixelShader();
            using(var stream=typeof(DragDrapeEffect).Assembly.GetManifestResourceStream(resource))result.SetStreamSource(stream);
            result.Freeze();return result;
        }
        internal DragDrapeEffect(bool mature=false){PixelShader=mature ? matureShader.Value : shader;UpdateShaderValue(InputProperty);UpdateShaderValue(OffsetProperty);}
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
        bool drapeAttached,matureFabric,settlingCarry;
        readonly MatureCarry horizontalCarry=new MatureCarry();
        MatureCarryEffect horizontalCloth;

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
            if(drapeEffect==null || matureFabric!=app.State.MatureForm){
                matureFabric=app.State.MatureForm;
                drapeEffect=new DragDrapeEffect(matureFabric);windblownEffect=new DragDrapeEffect(matureFabric);
            }
            if(matureFabric && horizontalCloth==null)horizontalCloth=new MatureCarryEffect();
            drapeEffect.SetOffset(new Point());
            windblownEffect.SetOffset(new Point());
            current.Effect=ClothForPose(visiblePose);
            drapeAttached=true;drapeClock.Restart();StartMotionFrames(RenderDrape);
        }
        void RenderDrape()
        {
            if(!drapeAttached)return;
            bool held=pressed && dragged && dragReaction;
            if(!IsVisible || app.State.ReducedMotion || !visiblePose.StartsWith("drag-",StringComparison.Ordinal)){EndDrape();return;}
            double dt=drapeClock.Elapsed.TotalSeconds;
            if(dt<.005)return;
            drapeClock.Restart();drape.Step(dt,held,app.State.MatureForm);
            Point bend=drape.Offset;
            if(app.State.MatureForm){
                // Brocade takes a wide, low swing; the weight of the skirt
                // damps its vertical travel while retaining reversals.
                bend=new Point(bend.X*.86,bend.Y*.72);
            }
            drapeEffect.SetOffset(bend);
            // These drawings already include a billowing hem. Only its loose
            // tips should move farther; the full neutral sway would push them
            // through the edge of the illustrated canvas.
            windblownEffect.SetOffset(new Point(bend.X*.24,bend.Y*.56));
            // The shoulder follows first; the torso and the weighted hem
            // finish catching up after a turn or a release.
            carryTilt.Angle=bend.X*(app.State.MatureForm?8:15);
            carryLag.X=bend.X*(app.State.MatureForm?11:16);
            carryLag.Y=bend.Y*(app.State.MatureForm?29:43);
            if(matureFabric){
                horizontalCarry.Step(dt,drape.Velocity.X);
                horizontalCloth.Apply(horizontalCarry,bend.Y);
                if(HorizontalCarry(visiblePose) || settlingCarry){
                    // Rotate about the carried upper torso despite the shared rest
                    // layer's origin at the soles. The hem then follows its own spring.
                    carryTilt.Angle=-horizontalCarry.Body*2.15;
                    carryLag.X=horizontalCarry.Body*5.3;
                    carryLag.Y=.76*horizontalCarry.Tuck+bend.Y*22;
                }
            }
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
            if(drape.AtRest && (!matureFabric || horizontalCarry.AtRest)){
                bool landed=settlingCarry;
                EndDrape();
                if(landed)DisplayPose(basePose);
            }
        }

        static bool HorizontalCarry(string pose)
        {
            return pose==DragPosture.Balance || pose==DragPosture.Brace || pose==DragPosture.FastRight || pose==DragPosture.FastLeft;
        }

        Effect ClothForPose(string pose)
        {
            if(matureFabric && HorizontalCarry(pose))return horizontalCloth;
            if(pose==DragPosture.Drop || (!app.State.MatureForm && (pose==DragPosture.FastRight || pose==DragPosture.FastLeft)))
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
            StopMotionFrames(RenderDrape);drapeAttached=false;drapeClock.Reset();
            current.Effect=null;previous.Effect=null;drape.Clear();
            carryLag.X=carryLag.Y=carryTilt.Angle=0;settlingCarry=false;horizontalCarry.Reset();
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
