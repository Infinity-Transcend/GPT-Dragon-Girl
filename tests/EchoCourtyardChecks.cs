using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lunaria
{
    internal static partial class Checks
    {
        private static void CheckCourtyardControls(string profile)
        {
            string directory=Path.Combine(profile,"courtyard");
            var app=new Companion(directory);
            var studio=new StudioWindow(app);
            var root=(FrameworkElement)studio.Content;
            Func<string,Button> button=name=>FindChild<Button>(root,b=>AutomationProperties.GetName(b)==name);
            Action<string> press=name=>{
                var control=button(name);
                if(control==null || !control.IsEnabled)throw new Exception("Unavailable courtyard control: "+name);
                control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            try {
                studio.ShowPage("echoes");
                root.Measure(new Size(900,750));root.Arrange(new Rect(0,0,900,750));root.UpdateLayout();
                Expect(app.EchoCount==0 && !button("收回全部分身").IsEnabled,"Existing or new profiles start with no extra desk windows");
                press("召唤星笺");
                press("召唤绒雪");
                Expect(app.EchoCount==2 && !app.EchoExists(1) && button("收回星笺")!=null,"Each courtyard button summons the named resident");
                var saved=new Companion(directory);
                Expect(saved.EchoExists(2) && saved.EchoExists(3),"Specific residents survive a disk-backed restart");
                press("收回星笺");press("召唤铃音");press("集合到本体身边");press("收回全部分身");
                Expect(!button("集合到本体身边").IsEnabled && app.EchoCount==0,"Returning residents updates both the card and group controls");
                foreach (var scene in EchoDuet.All) {
                    press(scene.Title);
                    if (FindChild<Image>(root,im=>im.Source==app.Art(scene.LeftPose))==null ||
                        FindChild<Image>(root,im=>im.Source==app.Art(scene.RightPose))==null ||
                        FindChild<TextBlock>(root,t=>t.Text.Contains(scene.LeftWords))==null ||
                        FindChild<TextBlock>(root,t=>t.Text.Contains(scene.RightWords))==null)
                        throw new Exception("Wrong pair in encounter preview: "+scene.Title);
                }
                Expect(true,"All six encounter previews show both illustrated poses and matching replies");
                studio.ShowPage("settings");
                root.UpdateLayout();
                press("随桌回应，已开启");
                Expect(!app.State.DeskAwareness && !new Companion(directory).State.DeskAwareness,"Disabling desktop responses survives restart");
                press("随桌回应，已关闭");
                Expect(app.State.DeskAwareness && new Companion(directory).State.DeskAwareness,"Desktop responses can be turned back on independently");
            }
            finally {
                studio.Close();
                if (Directory.Exists(directory)) {
                    foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
                    Directory.Delete(directory);
                }
            }
        }
    }
}
