using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Lunaria
{
    // Signed responses measured on the same clock as the desktop movement.
    // A reversal first turns the waist, then the wings, then the train.
    internal sealed class MatureCarry
    {
        internal double Body, Wings, Hem, Hair, Tuck;
        double hemFeed;
        internal void Step(double seconds,double velocity)
        {
            double dt=Math.Max(0,Math.Min(.12,seconds));
            double speed=Math.Abs(velocity);
            double wind=Math.Tanh(-velocity/570);
            double cross=Math.Max(0,Math.Min(1,(speed-240)/490));
            double tucked=cross*cross*(3-2*cross);
            Body=Follow(Body,wind,dt,.064);
            Hair=Follow(Hair,wind,dt,.092);
            Wings=Follow(Wings,wind,dt,.126);
            hemFeed=Follow(hemFeed,wind,dt,.083);
            Hem=Follow(Hem,hemFeed,dt,.112);
            Tuck=Follow(Tuck,tucked,dt,tucked>Tuck?.14:.23);
        }
        static double Follow(double value,double target,double dt,double response)
        {return value+(target-value)*(1-Math.Exp(-dt/response));}
        internal bool AtRest { get {return Math.Abs(Body)+Math.Abs(Wings)+Math.Abs(Hem)+Math.Abs(Hair)+Tuck<.006;} }
        internal void Reset(){Body=Wings=Hem=Hair=Tuck=hemFeed=0;}
    }

    internal sealed class MatureCarryEffect : ShaderEffect
    {
        static readonly PixelShader shader=LoadShader();
        static readonly DependencyProperty InputProperty=RegisterPixelShaderSamplerProperty("Input",typeof(MatureCarryEffect),0,SamplingMode.Bilinear);
        static readonly DependencyProperty TorsoWingProperty=Constant("TorsoWing",0);
        static readonly DependencyProperty HairHemProperty=Constant("HairHem",1);
        static readonly DependencyProperty TuckDropProperty=Constant("TuckDrop",2);
        static DependencyProperty Constant(string name,int register)
        {
            return DependencyProperty.Register(name,typeof(Point),typeof(MatureCarryEffect),
                new UIPropertyMetadata(new Point(),PixelShaderConstantCallback(register)));
        }
        static PixelShader LoadShader()
        {
            var result=new PixelShader();
            using(var stream=typeof(MatureCarryEffect).Assembly.GetManifestResourceStream("art.mature-carry.ps"))
                result.SetStreamSource(stream);
            result.Freeze();return result;
        }
        internal MatureCarryEffect()
        {
            PixelShader=shader;
            UpdateShaderValue(InputProperty);UpdateShaderValue(TorsoWingProperty);
            UpdateShaderValue(HairHemProperty);UpdateShaderValue(TuckDropProperty);
        }
        internal void Apply(MatureCarry carry,double vertical)
        {
            SetValue(TorsoWingProperty,new Point(carry.Body,carry.Wings));
            SetValue(HairHemProperty,new Point(carry.Hair,carry.Hem));
            SetValue(TuckDropProperty,new Point(carry.Tuck,vertical));
        }
    }
}
