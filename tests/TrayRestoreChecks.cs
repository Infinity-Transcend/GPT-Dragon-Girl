using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal void CloseTrayTestWindow()
        {
            quitting = true;
            if (studio != null) studio.Close();
            if (music != null) music.Dispose();
        }
    }

    internal static partial class Checks
    {
        [DllImport("user32.dll", EntryPoint = "IsWindowVisible")]
        private static extern bool TrayTestNativeVisible(IntPtr window);

        private static void CheckTrayRestore(string profile)
        {
            string path = Path.Combine(profile, "tray-window");
            var app = new Companion(path);
            app.State.Quiet = true;
            app.State.Roam = false;
            app.State.AlwaysOnTop = false;
            app.State.Provider = "offline";
            var pet = new PetWindow(app);
            app.AttachSceneTestPet(pet);
            try
            {
                pet.Show();
                app.RestoreEchoes();
                app.AddEcho(1);
                app.OpenPanel("journal");
                var house = Application.Current.Windows.OfType<StudioWindow>().Single();
                house.UpdateLayout();
                var root = (FrameworkElement)house.Content;
                var draft = FindChild<TextBox>(root, t => AutomationProperties.GetName(t) == "新待办事项");
                draft.Text = "还没按添加的事项";
                var trayButton = FindChild<Button>(root, b => AutomationProperties.GetName(b) == "最小化到系统托盘");
                var taskbarButton = FindChild<Button>(root, b => AutomationProperties.GetName(b) == "最小化");
                var hwnd = new WindowInteropHelper(house).Handle;
                Rect bounds = house.RestoreBounds;
                trayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(!house.IsVisible && !TrayTestNativeVisible(hwnd) && house.TrayPage == "journal" &&
                    pet.IsVisible && app.EchoUnderTest(1).IsVisible,
                    "Minimizing the house to tray hides its HWND and keeps the pet and echo on the desktop");
                app.State.FocusEndUtc = DateTime.UtcNow.AddSeconds(-1).Ticks;
                app.Tick();
                Expect(app.State.FocusCount == 1 && !house.IsVisible,
                    "The background clock finishes a focus session while the house stays in the tray");
                app.OpenHouse();
                house.UpdateLayout();
                Expect(TrayTestNativeVisible(hwnd) && house.TrayPage == null && draft.IsVisible &&
                    draft.Text == "还没按添加的事项" && house.RestoreBounds == bounds,
                    "Tray restore reopens the same journal, unsent draft and window bounds");
                house.WindowState = WindowState.Maximized;
                trayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                app.OpenHouse();
                Expect(house.IsVisible && house.WindowState == WindowState.Maximized && draft.IsVisible,
                    "A maximized house restores maximized on its original page");
                house.WindowState = WindowState.Normal;
                trayButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                app.OpenPanel("music");
                house.UpdateLayout();
                Expect(FindChild<Slider>(root, s => s.IsVisible && AutomationProperties.GetName(s) == "播放进度") != null,
                    "Explicit tray navigation opens the requested room from the hidden house");
                taskbarButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(house.WindowState == WindowState.Minimized && house.TrayPage == null,
                    "The ordinary minimize button still minimizes to the taskbar");
            }
            finally
            {
                app.CloseTrayTestWindow();
                app.CloseEchoes();
                app.AttachSceneTestPet(null);
                pet.Close();
                if (Directory.Exists(path))
                {
                    foreach (var file in Directory.GetFiles(path)) File.Delete(file);
                    Directory.Delete(path);
                }
            }
        }
    }
}
