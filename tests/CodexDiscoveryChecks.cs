using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckCodexDiscovery(string root)
        {
            string folder=Path.Combine(root,"new-public-profile");
            Directory.CreateDirectory(folder);
            var state=new StateStore(folder).Load();
            Expect(PublicProfile.DirectoryPath==Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GPTDragonGirl") &&
                PublicProfile.InstanceMutex==@"Local\GPTDragonGirl.Instance" && PublicProfile.ShowEvent==@"Local\GPTDragonGirl.Show","Public app has independent per-user storage, startup and instance identifiers");
            Expect(state.Provider=="local" && state.LinkedThread=="" && state.InstantPairingCode=="" && state.ChatGptUrl=="" &&
                state.QueuedText=="" && state.ChatGptPendingDraft=="" && state.InstantPendingDraft=="","First launch has no account, conversation or delivery queue");
            Expect(state.MusicFiles.Count==0 && state.Postcards.Count==0 && state.EchoSeats.Count==0 && state.WeatherPlaces.Count==0 &&
                state.HighScore==0 && state.ChimeBest==0 && state.CanalBest==0 && state.FocusCount==0 &&
                state.CalendarEntries.Count==0 && state.Tasks.Count==0 && state.Note=="","Public defaults start without personal data, songs, progress or reminders");
            string oldFixture=Environment.GetEnvironmentVariable(ChatRecoveryChecks.Marker);
            Environment.SetEnvironmentVariable(ChatRecoveryChecks.Marker,folder);
            var reader=new ThreadReader(()=>Assembly.GetExecutingAssembly().Location);
            var app=new Companion(folder,reader,null);
            var dialog=app.ChatSettingsWindow();
            var context=SynchronizationContext.Current;
            try{
                // RaiseEvent below runs outside Application.Run in this test host.
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dialog.Dispatcher));
                dialog.ShowActivated=false;dialog.Show();dialog.UpdateLayout();
                var form=(FrameworkElement)dialog.Content;
                var provider=FindChild<ComboBox>(form,c=>AutomationProperties.GetName(c)=="对话连接方式");
                provider.SelectedIndex=3;
                var probe=FindChild<Button>(form,b=>Equals(b.Content,"检测本机 Codex"));
                var preview=FindChild<Button>(form,b=>Equals(b.Content,"核对聊天标题"));
                var save=FindChild<Button>(form,b=>Equals(b.Content,"保存连接"));
                var target=FindChild<TextBox>(form,t=>t.IsVisible);
                string log=Path.Combine(folder,"methods");
                Expect(!File.Exists(log) && !File.Exists(Path.Combine(folder,"companion.xml")),"Viewing the Codex setup performs no scan or binding");
                probe.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>probe.IsEnabled,"Local Codex detection",25000);
                Expect(File.ReadAllLines(log).SequenceEqual(new[]{"initialize","model/list"}) && app.State.Provider=="local","Explicit detection reads the local model catalog without listing or reading chats");
                string id=Guid.NewGuid().ToString("D");
                target.Text="codex://threads/"+id;
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(dialog.IsVisible && app.State.LinkedThread=="","Saving a new Codex target requires reviewing the exact selected chat");
                preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>preview.IsEnabled,"Codex chat metadata preview",25000);
                Expect(File.ReadAllLines(log).Last()=="thread/read" && app.State.Provider=="local" &&
                    FindChild<TextBlock>(form,t=>t.Text.Contains("「Fixture」"))!=null,"Title verification shows the chosen chat without reading turns or changing connection");
                target.Text=Guid.NewGuid().ToString("D");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(dialog.IsVisible && app.State.LinkedThread=="","Changing the pasted destination invalidates the previous title confirmation");
                target.Text=id;
                preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>preview.IsEnabled,"Verify exact target",25000);
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var restored=new StateStore(folder).Load();
                Expect(restored.Provider=="codex" && restored.LinkedThread==id && !File.ReadAllLines(log).Contains("thread/turns/list"),
                    "Explicit save persists only the verified local Codex conversation without sending any message");
            }finally{
                SynchronizationContext.SetSynchronizationContext(context);
                if(dialog.IsVisible)dialog.Close();
                reader.Dispose();
                Environment.SetEnvironmentVariable(ChatRecoveryChecks.Marker,oldFixture);
                foreach(string name in new[]{"methods","companion.xml","companion.xml.bak","companion.xml.tmp"})File.Delete(Path.Combine(folder,name));
                Directory.Delete(folder);
            }
        }
    }
}
