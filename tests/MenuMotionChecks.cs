using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace Lunaria
{
    internal sealed partial class PetWindow
    {
        internal void InvokeMovementMenu(string title)
        {
            var click=new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right);
            click.RoutedEvent=UIElement.MouseRightButtonUpEvent;
            RaiseEvent(click);
            if(openMenu==null || !openMenu.IsOpen)throw new InvalidOperationException("Right-click menu did not open");
            var item=openMenu.Items.OfType<MenuItem>().Single(m=>Equals(m.Header,title));
            if(!item.IsEnabled)throw new InvalidOperationException("Disabled desktop command: "+title);
            var peer=new MenuItemAutomationPeer(item);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        }

        internal bool ShowingManualMovement { get { return walking || Flying; } }
    }

    internal static partial class Checks
    {
        private static void CheckMovementMenu(string profile)
        {
            var directory=Path.Combine(profile,"movement-menu");
            var app=new Companion(directory);
            app.State.AlwaysOnTop=false; app.State.Roam=false; app.State.Scale=.7;
            var pet=new PetWindow(app);
            app.AttachSceneTestPet(pet);
            try {
                pet.Show();
                PumpUntil(()=>pet.IsLoaded,"menu fixture load",4000);
                foreach(string name in new[]{"立即散步","展翅飞行","乘风回旋"}) {
                    bool walking=name=="立即散步";
                    FlightStyle style=name=="乘风回旋"?FlightStyle.Bank:FlightStyle.Cruise;
                    var locations=new HashSet<Point>();
                    double progress=0;
                    Action sample=()=>{
                        Rect area;
                        if(pet.TryBounds(out area))locations.Add(area.TopLeft);
                    };
                    Action<BitmapSource,double,double,bool> step=(image,phase,cycles,toRight)=>{
                        if(walking){sample();progress=Math.Max(progress,phase/cycles);}
                    };
                    Action<double,double,bool,FlightStyle> fly=(seconds,total,toRight,kind)=>{
                        if(!walking && kind==style){sample();progress=Math.Max(progress,seconds/total);}
                    };
                    app.WalkFrameShown+=step;
                    app.FlightFrameShown+=fly;
                    try {
                        pet.InvokeMovementMenu(name);
                        PumpUntil(()=>locations.Count>=3,name+" starts physical movement from its context menu",15000);
                        PumpUntil(()=>!pet.ShowingManualMovement,name+" completes its route",23000);
                        double horizontal=locations.Max(p=>p.X)-locations.Min(p=>p.X);
                        double vertical=locations.Max(p=>p.Y)-locations.Min(p=>p.Y);
                        Expect(locations.Count>=8 && Math.Max(horizontal,vertical)>12 && progress>.96,
                            "Desktop context menu plays to its endpoint with roaming disabled / "+name);
                    }
                    finally { app.WalkFrameShown-=step; app.FlightFrameShown-=fly; }
                }
            }
            finally {
                app.AttachSceneTestPet(null); pet.Close();
                if (Directory.Exists(directory)) {
                    foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                    Directory.Delete(directory);
                }
            }
        }
    }
}
