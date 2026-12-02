using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal string KugouBrowserDirectory {get{return Path.Combine(browserProfileRoot,"Kugou-WebView");}}
        KugouPlayerWindow kugouWindow;
        internal void OpenKugou(string query)
        {
            if(kugouWindow!=null){
                kugouWindow.Go(String.IsNullOrWhiteSpace(query)?null:KugouOnline.Search(query));return;
            }
            kugouWindow=new KugouPlayerWindow(KugouBrowserDirectory,KugouOnline.Search(query));
            kugouWindow.Closed+=delegate{kugouWindow=null;};
            kugouWindow.Show();
        }
    }
    public partial class StudioWindow
    {
        Border KugouCard()
        {
            var panel=new StackPanel();
            panel.Children.Add(Section("酷狗在线音乐",""));
            var status=Label("正在检测本机酷狗…",13,Muted);
            status.TextWrapping=TextWrapping.Wrap;panel.Children.Add(status);
            var query=Entry("歌名、歌手或专辑",false);query.MaxLength=120;query.Margin=new Thickness(0,7,0,3);
            panel.Children.Add(query);var actions=new WrapPanel();panel.Children.Add(actions);
            Action web=delegate {app.OpenKugou(query.Text);};
            query.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;web();}};
            actions.Children.Add(Pill("打开酷狗网页版",web,true));
            var desktop=Pill("打开本机酷狗",delegate {
                try{if(!KugouOnline.StartDesktop())status.Text="未找到酷狗客户端，可使用网页版。";}
                catch(Exception){status.Text="酷狗未能启动，请检查本机安装。";}
            },false);actions.Children.Add(desktop);
            var controls=new WrapPanel();panel.Children.Add(controls);
            var previous=Pill("酷狗上一首",delegate{},false);
            var toggle=Pill("播放",delegate{},false);
            var next=Pill("酷狗下一首",delegate{},false);
            foreach(var b in new[]{previous,toggle,next})controls.Children.Add(b);
            bool busy=false;
            Action refresh=async delegate {
                if(busy)return;
                busy=true;
                KugouStatus found=null;
                try{found=await KugouOnline.InspectAsync().ConfigureAwait(false);}catch(Exception){}
                var info=found;
                KugouDispatch.Post(panel.Dispatcher,delegate{
                    busy=false;
                    if(!panel.IsLoaded || !panel.IsVisible)return;
                    if(info==null){status.Text="暂时无法读取酷狗状态，可打开网页版或重新检测。";return;}
                    status.Text=info.Description;
                    desktop.IsEnabled=info.Executable.Length>0;
                    controls.Visibility=info.HasSession?Visibility.Visible:Visibility.Collapsed;
                    previous.IsEnabled=info.CanPrevious;next.IsEnabled=info.CanNext;toggle.IsEnabled=info.CanToggle;
                    toggle.Content=info.Playing?"暂停酷狗":"播放酷狗";AutomationProperties.SetName(toggle,(string)toggle.Content);
                });
            };
            Action<KugouCommand> send=async delegate(KugouCommand command){
                controls.IsEnabled=false;
                bool accepted=false;
                try{accepted=await KugouOnline.SendAsync(command).ConfigureAwait(false);}catch(Exception){}
                KugouDispatch.Post(panel.Dispatcher,delegate{
                    controls.IsEnabled=true;
                    if(!panel.IsLoaded || !panel.IsVisible)return;
                    if(accepted)refresh();else status.Text="酷狗当前未接受播放指令，可在客户端中选歌。";
                });
            };
            previous.Click+=delegate{send(KugouCommand.Previous);};toggle.Click+=delegate{send(KugouCommand.Toggle);};
            next.Click+=delegate{send(KugouCommand.Next);};controls.Visibility=Visibility.Collapsed;
            actions.Children.Add(Pill("检测连接",refresh,false));
            var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
            timer.Tick+=delegate{refresh();};
            panel.IsVisibleChanged+=delegate{
                if(panel.IsVisible){timer.Start();refresh();}else timer.Stop();
            };
            panel.Unloaded+=delegate{timer.Stop();};
            var card=Card(panel);card.Margin=new Thickness(0,0,0,12);return card;
        }
    }

    internal static class KugouDispatch
    {
        internal static void Post(Dispatcher dispatcher,Action callback)
        {
            if(!dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished)dispatcher.BeginInvoke(callback);
        }
    }
    internal sealed class KugouPlayerWindow : Window
    {
        readonly WebView2 web=new WebView2();
        readonly TextBlock notice;
        Uri requested;bool closed;
        internal KugouPlayerWindow(string directory,Uri initial)
        {
            requested=initial;
            Title="酷狗在线音乐";
            Width=980;Height=660;MinWidth=480;MinHeight=340;
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            var body=new DockPanel();var row=new DockPanel{Margin=new Thickness(10,6,10,6)};
            var external=new Button{Content="在浏览器中打开",Padding=new Thickness(9,4,9,4)};
            external.Click+=delegate{
                Uri page;
                if(web.CoreWebView2==null || !Uri.TryCreate(web.CoreWebView2.Source,UriKind.Absolute,out page) ||
                    page.Scheme!="https")page=requested;
                try{Process.Start(new ProcessStartInfo(page.AbsoluteUri){UseShellExecute=true});}
                catch(Exception){notice.Text="无法打开默认浏览器。";}
            };
            DockPanel.SetDock(external,Dock.Right);row.Children.Add(external);
            var reload=new Button{Content="刷新",Padding=new Thickness(9,4,9,4),Margin=new Thickness(4,0,4,0)};
            reload.Click+=delegate{if(web.CoreWebView2!=null)web.Reload();};
            DockPanel.SetDock(reload,Dock.Right);row.Children.Add(reload);
            notice=new TextBlock{Text="正在连接酷狗音乐…",VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
            row.Children.Add(notice);DockPanel.SetDock(row,Dock.Top);body.Children.Add(row);
            body.Children.Add(web);Content=body;
            Loaded+=delegate{Initialize(directory);};
            Closed+=delegate{closed=true;web.Dispose();};
        }
        async void Initialize(string directory)
        {
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,directory).ConfigureAwait(false);
                KugouDispatch.Post(Dispatcher,()=>{if(!closed)InitializeView(env);});
            }catch(Exception){KugouDispatch.Post(Dispatcher,ShowWebError);}
        }
        void ShowWebError()
        {if(!closed)notice.Text="网页播放器未能启动，可以在浏览器中打开酷狗。";}
        async void InitializeView(CoreWebView2Environment env)
        {
            try{
                await web.EnsureCoreWebView2Async(env).ConfigureAwait(false);
                KugouDispatch.Post(Dispatcher,delegate{
                    if(closed)return;
                    web.CoreWebView2.NewWindowRequested+=delegate(object sender,CoreWebView2NewWindowRequestedEventArgs e){
                        // The official site opens songs in a second tab. Reuse this player.
                        e.Handled=true;
                        Uri song;if(Uri.TryCreate(e.Uri,UriKind.Absolute,out song) &&
                            song.Scheme=="https" && (song.Host=="kugou.com" || song.Host.EndsWith(".kugou.com",StringComparison.OrdinalIgnoreCase)))
                            web.CoreWebView2.Navigate(song.AbsoluteUri);
                    };
                    web.NavigationCompleted+=delegate(object sender,CoreWebView2NavigationCompletedEventArgs e){
                        notice.Text=e.IsSuccess?"酷狗音乐 · 官方网页版":"酷狗页面暂时无法载入，可刷新或在浏览器中打开。";
                    };
                    try{web.CoreWebView2.Navigate(requested.AbsoluteUri);}catch(Exception){ShowWebError();}
                });
            }catch(Exception){KugouDispatch.Post(Dispatcher,ShowWebError);}
        }
        internal void Go(Uri target)
        {
            if(target!=null){requested=target;if(web.CoreWebView2!=null)web.CoreWebView2.Navigate(target.AbsoluteUri);}
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Show();Activate();
        }
    }
}
