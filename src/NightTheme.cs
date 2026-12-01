using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;

namespace Lunaria
{
    // Night mode belongs to the house. Its windows share a setting and named
    // colours; the sprite, painted landscapes and other WPF windows keep theirs.
    internal static class HouseTheme
    {
        internal static readonly DependencyProperty NightProperty=DependencyProperty.RegisterAttached(
            "Night",typeof(bool),typeof(HouseTheme),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits,NightChanged));
        static readonly RelativeSource ancestor=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(FrameworkElement),1);
        static readonly Dictionary<string,Paint> colours=new Dictionary<string,Paint>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string,string> surfaces=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"#F9F8FB","#111115"},{"#FDFCFE","#151519"},{"#F1EDF5","#19191F"},{"#FFFFFF","#202026"},
            {"#FBFAFC","#19191F"},{"#FAF8FC","#1B1B21"},{"#F4F0F8","#303039"},{"#DED3EB","#3B304B"},
            {"#E3D9EF","#393044"},{"#E5DFEB","#3D3C46"},{"#D6CFDF","#666074"},{"#C7BFCE","#686371"},
            {"#7558A8","#715095"},{"#80649E","#694D83"},{"#F2EFF5","#2C2933"},{"#F1EAF5","#322B39"},
            {"#EEE7F5","#28242F"},{"#DAD2EE","#44364F"},{"#EAE4F1","#29252F"},{"#E1D9EF","#41374D"}
        };
        static readonly Dictionary<string,string> inks=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"#30293D","#F5F3F8"},{"#736C80","#C0BAC9"},{"#7558A8","#CFB4F1"},{"#847D8F","#B9B4C5"},
            {"#675875","#D4CBDE"},{"#A499AD","#B9B0C6"},{"#735299","#DCBFEE"},{"#8F454B","#FFB7BE"}
        };
        internal static Color Parse(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
        sealed class Paint : IValueConverter
        {
            internal Color Day,Dark;
            public object Convert(object value,Type t,object parameter,CultureInfo culture){return true.Equals(value)?Dark:Day;}
            public object ConvertBack(object value,Type t,object parameter,CultureInfo culture){return Binding.DoNothing;}
        }
        static byte Mix(byte a,int b,double proportion){return (byte)Math.Round(a*(1-proportion)+b*proportion);}
        static Paint Pair(string hex,bool text)
        {
            string key=(text?"t":"b")+hex;
            Paint pair;if(colours.TryGetValue(key,out pair))return pair;
            var c=Parse(hex);string exact;
            double light=(.2126*c.R+.7152*c.G+.0722*c.B)/255;
            Color dark=c;
            if((text?inks:surfaces).TryGetValue(hex,out exact))dark=Parse(exact);
            else if(text && light<.8)
                dark=Color.FromArgb(c.A,Mix(c.R,247,.74),Mix(c.G,242,.74),Mix(c.B,251,.74));
            else if(!text && c.A>230 && light>.69)
                dark=Color.FromArgb(c.A,(byte)(28+(255-c.G)*.49),(byte)(27+(255-c.R)*.28),(byte)(31+(255-c.G)*.40));
            else if(!text && c.A<185 && c.R==255 && c.G==255 && c.B==255)dark.A=(byte)(c.A*.45);
            pair=new Paint{Day=c,Dark=dark};colours[key]=pair;return pair;
        }
        static Binding PaintBinding(Paint colour,DependencyObject source)
        {
            var binding=new Binding{Path=new PropertyPath("(0)",NightProperty),Mode=BindingMode.OneWay,
                Converter=colour,FallbackValue=colour.Day};
            if(source==null)binding.RelativeSource=ancestor;else binding.Source=source;
            return binding;
        }
        internal static SolidColorBrush Brush(string hex,bool text=false,DependencyObject source=null)
        {
            var pair=Pair(hex,text);var result=new SolidColorBrush(pair.Day);
            if(pair.Day==pair.Dark){result.Freeze();return result;}
            BindingOperations.SetBinding(result,SolidColorBrush.ColorProperty,PaintBinding(pair,source));return result;
        }
        internal static LinearGradientBrush Gradient(string left,string right,double angle)
        {
            var brush=new LinearGradientBrush(Parse(left),Parse(right),angle);
            BindingOperations.SetBinding(brush.GradientStops[0],GradientStop.ColorProperty,PaintBinding(Pair(left,false),null));
            BindingOperations.SetBinding(brush.GradientStops[1],GradientStop.ColorProperty,PaintBinding(Pair(right,false),null));
            return brush;
        }
        static ResourceDictionary LoadControls()
        {
            using(var stream=typeof(HouseTheme).Assembly.GetManifestResourceStream("Lunaria.NightControls.xaml"))
                return (ResourceDictionary)XamlReader.Load(stream);
        }
        static readonly DependencyProperty ControlsProperty=DependencyProperty.RegisterAttached("Controls",typeof(ResourceDictionary),typeof(HouseTheme));
        internal static void ApplyWindow(Window window,bool dark)
        {
            window.SetValue(NightProperty,dark);
        }
        static void NightChanged(DependencyObject sender,DependencyPropertyChangedEventArgs args)
        {
            var window=sender as Window;
            if(window==null)return;
            bool dark=(bool)args.NewValue;
            var dict=(ResourceDictionary)window.GetValue(ControlsProperty);
            if(dark && dict==null){dict=LoadControls();window.SetValue(ControlsProperty,dict);}
            if(dict!=null){
                var merged=window.Resources.MergedDictionaries;
                if(dark && !merged.Contains(dict))merged.Add(dict);
                if(!dark && merged.Contains(dict))merged.Remove(dict);
            }
        }
        internal static void Follow(Window child,Window owner,bool dark)
        {
            if(owner==null){ApplyWindow(child,dark);return;}
            BindingOperations.SetBinding(child,NightProperty,new Binding{Source=owner,Path=new PropertyPath("(0)",NightProperty),
                Mode=BindingMode.OneWay,FallbackValue=dark});
        }
    }
    public partial class StudioWindow
    {
        internal static void ThemeConnectionDialog(Window dialog,bool dark)
        {
            HouseTheme.Follow(dialog,dialog.Owner,dark);
            dialog.Background=HouseTheme.Brush("#F5F5F5",false,dialog);
            dialog.Foreground=HouseTheme.Brush("#000000",true,dialog);
            var stack=(StackPanel)dialog.Content;
            foreach(var child in stack.Children){
                var label=child as TextBlock;
                if(label!=null && label.ReadLocalValue(TextBlock.ForegroundProperty)!=DependencyProperty.UnsetValue){
                    var colour=label.Foreground as SolidColorBrush;
                    if(colour!=null)label.Foreground=HouseTheme.Brush(colour.Color.ToString(),true,dialog);
                }
            }
        }
    }
}
