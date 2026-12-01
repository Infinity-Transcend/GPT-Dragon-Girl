using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace Lunaria
{
    public partial class PetState
    {
        public bool AutoCheckUpdates;
        public long LastUpdateCheckUtc, UpdateBlockedUntilUtc;
        public string AvailableRelease="", AnnouncedRelease="";
    }

    internal static class ReleaseFeed
    {
        internal const string Site="https://github.com/Infinity-Transcend/GPT-Dragon-Girl";
        internal const string Endpoint="https://api.github.com/repos/Infinity-Transcend/GPT-Dragon-Girl/releases/latest";
        internal static readonly Version Current=Assembly.GetExecutingAssembly().GetName().Version;
        internal static readonly HttpClient Client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})
            {Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024};

        internal static Version ParseTag(string tag)
        {
            Version version;
            if(tag==null || !Regex.IsMatch(tag,@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z") ||
                !Version.TryParse(tag.Substring(1),out version) || version.Major>65534 || version.Minor>65534 || version.Build>65534)return null;
            return version;
        }

        internal static string ReadTag(string body)
        {
            var json=new JavaScriptSerializer().DeserializeObject(body) as Dictionary<string,object>;
            object draft,prerelease,tag;
            if(json==null || !json.TryGetValue("draft",out draft) || !(draft is bool) ||
                !json.TryGetValue("prerelease",out prerelease) || !(prerelease is bool) ||
                !json.TryGetValue("tag_name",out tag) || !(tag is string))
                throw new FormatException();
            if((bool)draft || (bool)prerelease)return null;
            if(ParseTag((string)tag)==null)throw new FormatException();
            return (string)tag;
        }

        internal static DateTime RetryAt(HttpResponseMessage response,DateTime now)
        {
            DateTime retry=now.AddMinutes(15);
            var after=response.Headers.RetryAfter;
            if(after!=null && after.Date.HasValue)retry=after.Date.Value.UtcDateTime;
            else if(after!=null && after.Delta.HasValue)retry=now.AddSeconds(Math.Min(86400,after.Delta.Value.TotalSeconds));
            else {
                IEnumerable<string> values;
                if(response.Headers.TryGetValues("X-RateLimit-Reset",out values))foreach(string s in values){
                    long seconds;
                    if(long.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out seconds) && seconds<253402300799L)
                        retry=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(seconds);
                    break;
                }
            }
            return retry<now.AddSeconds(10) ? now.AddSeconds(10) : retry;
        }
    }

    public sealed partial class Companion
    {
        CancellationTokenSource releaseRequest;
        internal HttpClient UpdateClient=ReleaseFeed.Client;
        internal bool CheckingRelease {get{return releaseRequest!=null;}}
        internal string ReleaseStatus {get;private set;}
        internal bool HasNewRelease {get{var version=ReleaseFeed.ParseTag(State.AvailableRelease);return version!=null && version>ReleaseFeed.Current;}}

        internal bool AutoUpdateDue(DateTime now)
        {
            return State.AutoCheckUpdates && !CheckingRelease && now.Ticks>=State.UpdateBlockedUntilUtc &&
                (State.LastUpdateCheckUtc>now.Ticks || now.Ticks-State.LastUpdateCheckUtc>=TimeSpan.TicksPerDay);
        }
        internal void ToggleUpdateCheck()
        {
            State.AutoCheckUpdates=!State.AutoCheckUpdates;
            if(!State.AutoCheckUpdates && releaseRequest!=null){
                var request=releaseRequest; releaseRequest=null;request.Cancel();
            }
            ReleaseStatus=null;Save();
        }
        internal async void BeginReleaseCheck(){await CheckReleaseAsync(false,UpdateClient);}

        internal async Task CheckReleaseAsync(bool manual,HttpClient client)
        {
            DateTime now=DateTime.UtcNow;
            if(quitting || CheckingRelease || (!manual && !AutoUpdateDue(now)))return;
            if(State.UpdateBlockedUntilUtc>now.Ticks){
                ReleaseStatus="GitHub 暂时限制检查频率，请稍后再试。";return;
            }
            var request=new CancellationTokenSource();releaseRequest=request;
            ReleaseStatus="正在检查 GitHub 发布页…";
            State.LastUpdateCheckUtc=now.Ticks;Save();
            try {
                using(var message=new HttpRequestMessage(HttpMethod.Get,ReleaseFeed.Endpoint)){
                    message.Headers.UserAgent.ParseAdd("GPT-Dragon-Girl/"+ReleaseFeed.Current.ToString(3));
                    message.Headers.Accept.ParseAdd("application/vnd.github+json");
                    using(var response=await client.SendAsync(message,request.Token)){
                        if(request!=releaseRequest || quitting)return;
                        if((int)response.StatusCode==429 || response.StatusCode==HttpStatusCode.Forbidden){
                            State.UpdateBlockedUntilUtc=ReleaseFeed.RetryAt(response,now).Ticks;Save();
                            ReleaseStatus="GitHub 暂时限制检查频率，请稍后再试。";return;
                        }
                        if(response.StatusCode==HttpStatusCode.NotFound){
                            State.AvailableRelease="";Save();ReleaseStatus="GitHub 尚未提供公开的稳定版本。";return;
                        }
                        response.EnsureSuccessStatusCode();
                        string body=await response.Content.ReadAsStringAsync();
                        if(request!=releaseRequest || quitting)return;
                        string tag=ReleaseFeed.ReadTag(body);
                        State.AvailableRelease=tag??"";
                        ReleaseStatus=tag==null ? "尚未找到稳定版本。" : HasNewRelease ? "发现新版本 "+tag+"。" : "当前已是最新稳定版。";
                        if(!manual && HasNewRelease && tag!=State.AnnouncedRelease && !State.Quiet && !State.Sleeping && FocusStatus=="idle"){
                            State.AnnouncedRelease=tag;
                            Notify("GPT龙娘有新版本",tag+" 已发布，可以到「桌宠设置 → 版本更新」查看。","happy");
                        }
                        Save();
                    }
                }
            }catch(Exception){
                if(request==releaseRequest && !quitting)ReleaseStatus="暂时无法检查更新，请稍后再试。";
            }finally{
                if(request==releaseRequest)releaseRequest=null;
                request.Dispose();
            }
        }
    }

    public partial class StudioWindow
    {
        Action AddReleaseSettings(StackPanel page)
        {
            var content=new StackPanel();
            var card=Card(content);card.Margin=new Thickness(0,15,0,0);page.Children.Add(card);
            content.Children.Add(Section("版本更新","v"+ReleaseFeed.Current.ToString(3)));
            var toggle=Setting(content,"自动检查新版本","开启后每天最多自动访问一次 GitHub，发现新版时提醒。",()=>app.State.AutoCheckUpdates,app.ToggleUpdateCheck);
            var status=Label("",12,Muted);status.TextWrapping=TextWrapping.Wrap;content.Children.Add(status);
            var row=new WrapPanel{Margin=new Thickness(0,8,0,0)};content.Children.Add(row);
            var check=ButtonShell("立即检查",false);row.Children.Add(check);
            var open=Pill("查看新版",delegate {
                if(!app.HasNewRelease)return;
                try{Process.Start(new ProcessStartInfo(ReleaseFeed.Site+"/releases/tag/"+app.State.AvailableRelease){UseShellExecute=true});}
                catch(System.ComponentModel.Win32Exception){MessageBox.Show("请在浏览器访问 "+ReleaseFeed.Site+"/releases","GPT龙娘");}
            },false);row.Children.Add(open);
            Action sync=delegate{
                toggle();check.IsEnabled=!app.CheckingRelease;
                status.Text=app.ReleaseStatus??(app.HasNewRelease?"可用版本 "+app.State.AvailableRelease:"可随时手动检查。");
                open.Visibility=app.HasNewRelease ? Visibility.Visible : Visibility.Collapsed;
            };
            check.Click+=async delegate{var task=app.CheckReleaseAsync(true,app.UpdateClient);sync();await task;sync();};
            sync();return sync;
        }
    }
}
