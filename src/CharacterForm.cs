using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Lunaria
{
    public partial class PetState
    {
        public bool MatureForm;
    }

    public sealed partial class Companion
    {
        public bool MatureForm { get { return State.MatureForm; } }
        public BitmapSource this[string pose] { get { return Art(pose); } }
        internal event Action FormChanged;
        internal string SwitchFormLabel { get { return MatureForm ? "变回 Q 版" : "变为成熟形态"; } }

        internal void SetForm(bool mature)
        {
            if (State.MatureForm == mature) return;
            State.MatureForm = mature;
            Save();
            if (storeError) { State.MatureForm = !mature; return; }
            if (pet != null) pet.FormChanged();
            foreach (var echo in echoes.Values) echo.FormChanged();
            var notify = PropertyChanged;
            if (notify != null) {
                notify(this, new PropertyChangedEventArgs("MatureForm"));
                notify(this, new PropertyChangedEventArgs(Binding.IndexerName));
            }
            var change = FormChanged;
            if (change != null) change();
            RefreshSceneForm();
            if (pet != null) pet.MarkTransformation();
        }

        // A window keeps its own pose and input state while a form change replaces its illustration.
        internal void ShowArt(Image image, string pose)
        {
            image.SetBinding(Image.SourceProperty, new Binding("[" + pose + "]") {
                Source = this, Mode = BindingMode.OneWay
            });
        }
    }

    internal sealed partial class PetWindow
    {
        internal void MarkTransformation()
        {
            if (!IsVisible || app.State.ReducedMotion) return;
            Scatter("✧·", "#BAA1DA", "#E1C584", 5, false);
            var light = new Ellipse { Width=123, Height=18, StrokeThickness=1.3,
                Stroke=Solid("#E8CDB0EE"), IsHitTestVisible=false,
                RenderTransformOrigin=new Point(.5,.5) };
            var scale=new ScaleTransform();
            var drift=new TranslateTransform();
            var transforms=new TransformGroup();
            transforms.Children.Add(scale);transforms.Children.Add(drift);light.RenderTransform=transforms;
            Canvas.SetLeft(light, (DesignWidth-light.Width)/2);
            Canvas.SetTop(light, 252);
            particles.Children.Add(light);
            var time=TimeSpan.FromMilliseconds(580);
            drift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-112,time));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.7,1.15,time));
            var fade=new DoubleAnimation(.82,0,time);
            fade.Completed+=delegate { particles.Children.Remove(light); };
            light.BeginAnimation(OpacityProperty,fade);
        }
    }

    internal static class FormArt
    {
        static readonly Dictionary<string,string> keys = BuildKeys();
        static Dictionary<string,string> BuildKeys()
        {
            var result = new Dictionary<string,string>(StringComparer.Ordinal);
            Action<string,string> add = (plate, poses) => {
                foreach (string pose in poses.Split(' ')) result.Add(pose, "mature-" + plate);
            };
            add("idle","idle"); add("welcome","wave happy"); add("bow","curtsy drag-land echo-bow-a");
            add("dance","stretch echo-wing-b"); add("heart","cheer"); add("read","focus");
            add("sleep","sleep"); add("rest","yawn"); add("tea","tea acorncup"); add("shy","shy");
            add("music","violin"); add("letter","letter"); add("write","write");
            add("sketch","sketch"); add("map","map"); add("star","star"); add("telescope","telescope");
            add("hush","think peek pat-timeout"); add("flower","flower"); add("picnic","picnic");
            add("origami","origami snipflake echo-star-a"); add("star","echo-star-b");
            add("scarf","scarf"); add("bell","bell"); add("water","water"); add("bake","bake snack chestnuts");
            add("ear","pat-ear"); add("horn","pat-horn"); add("tuck","pat-tuck");
            add("sleeve","pat-sleeve echo-bow-b"); add("palm","pat-palm echo-palm-a");
            add("welcome","echo-palm-b"); add("tail","pat-tail"); add("patwing","pat-wing echo-wing-a");
            add("lock","pat-lock"); add("lift","drag-lift"); add("descend","drag-drop");
            add("carry-steady","drag-brace-neutral drag-balance drag-fast-right drag-fast-left");
            add("glide","fly"); add("bank","fly-bank"); add("lantern","lantern");
            add("pace-plain-walk","walk-0 walk-1 walk-2 walk-3 walk-a walk-4 walk-5 walk-6 walk-7 walk-b");
            add("pace-lantern-walk","walk-lantern"); add("pace-posy-walk","walk-posy"); add("pace-mail-walk","walk-mail");
            add("earmuffs","earmuffs"); add("knit","knitmitts"); add("winter","snowglove");
            add("snowhare","snowhare"); add("snow","breathhands"); add("weatherlight","pocketheat");
            add("rain","rain rainbowl"); add("spring","rainboots"); add("fan","foldfan");
            add("summer","sunhat"); add("citrus","citrusice waterbottle"); add("autumn","leaflens");
            add("pressmaple","pressmaple"); add("flower","willowring"); add("seed","seedpot");
            add("rain","leafroof"); add("windfish","windfish");
            return result;
        }

        internal static string Resolve(string pose)
        {
            if (pose.StartsWith("scene-",StringComparison.Ordinal) || pose.StartsWith("pastime-",StringComparison.Ordinal)) return "mature-" + pose;
            string plate;
            return keys.TryGetValue(pose,out plate) ? plate : pose;
        }
    }
}
