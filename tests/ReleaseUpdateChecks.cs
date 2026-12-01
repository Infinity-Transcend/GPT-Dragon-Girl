using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static class ReleaseUpdateChecks
    {
        internal sealed class FeedHandler : HttpMessageHandler
        {
            internal int Requests;
            internal bool CorrectRequest;
            internal Func<Task<HttpResponseMessage>> Reply;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken token)
            {
                Requests++;
                CorrectRequest=message.Method==HttpMethod.Get && message.RequestUri.AbsoluteUri==ReleaseFeed.Endpoint &&
                    message.Content==null && message.Headers.Authorization==null &&
                    !message.Headers.Contains("Cookie") && message.Headers.UserAgent.ToString().StartsWith("GPT-Dragon-Girl/");
                return Reply();
            }
        }
        static HttpResponseMessage Release(string tag,bool candidate=false)
        {
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(
                "{\"tag_name\":\""+tag+"\",\"draft\":false,\"prerelease\":"+(candidate?"true":"false")+"}")};
        }
        internal static void Run(string parent,Action<bool,string> expect)
        {
            string folder=Path.Combine(parent,"release-check");
            var app=new Companion(folder);
            var handler=new FeedHandler();
            using(var http=new HttpClient(handler)){
                try{
                    string next="v"+ReleaseFeed.Current.Major+"."+(ReleaseFeed.Current.Minor+1)+".0";
                    handler.Reply=()=>Task.FromResult(Release(next));
                    app.CheckReleaseAsync(false,http).GetAwaiter().GetResult();
                    expect(!app.State.AutoCheckUpdates && handler.Requests==0,"Fresh profile makes no automatic update request");
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(handler.Requests==1 && handler.CorrectRequest && app.HasNewRelease && app.State.AvailableRelease==next &&
                        string.IsNullOrEmpty(app.State.AnnouncedRelease),"Manual update check uses the anonymous project release endpoint and offers the newer release");
                    app.ToggleUpdateCheck();
                    expect(new Companion(folder).State.AutoCheckUpdates && !app.AutoUpdateDue(DateTime.UtcNow),
                        "Update preference survives restart and a recent check prevents background polling");
                    app.State.LastUpdateCheckUtc=DateTime.UtcNow.AddDays(-2).Ticks;
                    app.CheckReleaseAsync(false,http).GetAwaiter().GetResult();
                    expect(handler.Requests==2 && app.State.AnnouncedRelease==next && !app.AutoUpdateDue(DateTime.UtcNow),
                        "Background check reports a new stable version once per release");
                    handler.Reply=()=>Task.FromResult(Release("v"+ReleaseFeed.Current.ToString(3)));
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(!app.HasNewRelease && app.ReleaseStatus.Contains("最新"),"A matching running assembly version is already current");
                    handler.Reply=()=>Task.FromResult(Release(next,true));
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(!app.HasNewRelease && ReleaseFeed.ReadTag("{\"tag_name\":\"v9.0.0\",\"draft\":true,\"prerelease\":false}")==null,
                        "Preview and draft releases never trigger update notices");
                    expect(ReleaseFeed.ParseTag("v1.1.0-rc.1")==null && ReleaseFeed.ParseTag("v1.2.3/path")==null &&
                        ReleaseFeed.ParseTag("v1.10.0")>ReleaseFeed.ParseTag("v1.9.9"),"Only stable numeric release tags generate release-page URLs");
                    handler.Reply=()=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(!app.HasNewRelease && app.ReleaseStatus.Contains("尚未"),"A project without releases remains usable");
                    handler.Reply=()=>{throw new HttpRequestException("simulated offline");};
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(!app.CheckingRelease && app.ReleaseStatus.Contains("稍后"),"Offline checks finish without blocking the pet");
                    var pending=new TaskCompletionSource<HttpResponseMessage>();handler.Reply=()=>pending.Task;
                    var checking=app.CheckReleaseAsync(true,http);int before=handler.Requests;
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(app.CheckingRelease && handler.Requests==before,"Concurrent update checks share one in-flight request");
                    app.ToggleUpdateCheck();pending.SetResult(Release(next));checking.GetAwaiter().GetResult();
                    expect(!app.State.AutoCheckUpdates && !app.CheckingRelease && !app.HasNewRelease,
                        "Turning checks off discards a late response and leaves manual checking available");
                    handler.Reply=()=>{
                        var r=new HttpResponseMessage((HttpStatusCode)429);
                        r.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromMinutes(5));
                        return Task.FromResult(r);
                    };
                    app.CheckReleaseAsync(true,http).GetAwaiter().GetResult();before=handler.Requests;
                    var restart=new Companion(folder);restart.CheckReleaseAsync(true,http).GetAwaiter().GetResult();
                    expect(handler.Requests==before && restart.State.UpdateBlockedUntilUtc>DateTime.UtcNow.AddMinutes(4).Ticks,
                        "GitHub rate-limit backoff survives restarting and suppresses repeated checks");
                }finally{
                    foreach(string name in new[]{"companion.xml","companion.xml.tmp","companion.xml.bak"})File.Delete(Path.Combine(folder,name));
                    if(Directory.Exists(folder))Directory.Delete(folder);
                }
            }
        }
    }

    internal static partial class Checks
    {
        static void CheckReleaseSettings(string parent)
        {
            string folder=Path.Combine(parent,"settings-release");
            var app=new Companion(folder);
            var handler=new ReleaseUpdateChecks.FeedHandler();
            handler.Reply=()=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){
                Content=new StringContent("{\"tag_name\":\"v65534.0.0\",\"draft\":false,\"prerelease\":false}")});
            using(var http=new HttpClient(handler)){
                app.UpdateClient=http;
                var studio=new StudioWindow(app);
                try{
                    studio.ShowActivated=false;studio.Show();studio.ShowPage("settings");studio.UpdateLayout();
                    var form=(FrameworkElement)studio.Content;
                    var toggle=FindChild<Button>(form,b=>AutomationProperties.GetName(b)=="自动检查新版本，已关闭");
                    var check=FindChild<Button>(form,b=>Equals(b.Content,"立即检查"));
                    var open=FindChild<Button>(form,b=>Equals(b.Content,"查看新版"));
                    Expect(toggle!=null && check!=null && open.Visibility==Visibility.Collapsed && handler.Requests==0,
                        "Opening update settings leaves automatic checks off and makes no request");
                    studio.Dispatcher.BeginInvoke(new Action(()=>check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
                    PumpUntil(()=>!app.CheckingRelease && open.Visibility==Visibility.Visible,"manual update UI completion",4000);
                    Expect(!app.State.AutoCheckUpdates && handler.Requests==1 && open.Visibility==Visibility.Visible,
                        "Manual check in settings offers the release page while automatic checks are off");
                    toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));studio.Refresh();
                    Expect(app.State.AutoCheckUpdates && AutomationProperties.GetName(toggle)=="自动检查新版本，已开启",
                        "The visible update switch reflects the enabled preference");
                    Expect(new Companion(folder).State.AutoCheckUpdates,"Restarting restores settings-page opt-in");
                }finally{
                    studio.Close();
                    foreach(string name in new[]{"companion.xml","companion.xml.tmp","companion.xml.bak"})File.Delete(Path.Combine(folder,name));
                    if(Directory.Exists(folder))Directory.Delete(folder);
                }
            }
        }
    }
}
