using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("GPT龙娘")]
[assembly: AssemblyDescription("白龙少女的桌面陪伴手帐")]
[assembly: AssemblyProduct("GPT龙娘")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Lunaria
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string directory = PublicProfile.DirectoryPath;
            try
            {
                System.Net.ServicePointManager.SecurityProtocol = System.Net.SecurityProtocolType.SystemDefault;
                bool first;
                using (var gate = new Mutex(true, PublicProfile.InstanceMutex, out first))
                using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, PublicProfile.ShowEvent))
                {
                    if (!first) { show.Set(); return 0; }
                    var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    var core = new Companion(directory);
                    if (args.Length == 2 && args[0] == "--link-chat")
                        core.BindSharedChat(args[1]);
                    if (args.Length == 2 && args[0] == "--link-instant")
                        core.BindInstant(args[1]);
                    if (args.Length == 2 && args[0] == "--remember-instant" && NativeInstantChatBridge.IsPairingCode(args[1]) &&
                        string.IsNullOrEmpty(core.State.InstantPairingCode) && string.IsNullOrEmpty(core.State.InstantPendingDraft))
                    {
                        core.State.InstantPairingCode=args[1];
                        core.Save();
                    }
                    core.Start();
                    var listener = ThreadPool.RegisterWaitForSingleObject(show, delegate { application.Dispatcher.BeginInvoke(new Action(() => core.OpenPanel("home"))); }, null, Timeout.Infinite, false);
                    try { return application.Run(); }
                    finally { listener.Unregister(null); gate.ReleaseMutex(); }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "GPT龙娘启动遇到问题", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
