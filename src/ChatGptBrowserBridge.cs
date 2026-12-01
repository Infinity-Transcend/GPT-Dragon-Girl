using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Lunaria
{
    internal sealed class ChatGptBrowserSnapshot
    {
        public bool Ready, Generating;
        public string Status;
        public List<SharedLine> Messages = new List<SharedLine>();
    }
    internal sealed class ChatGptBrowserDelivery
    {
        public bool Submitted, Confirmed;
        public string Status;
    }

    // This controller has exactly one web surface and a separate persistent profile.
    // Call from the WPF dispatcher. Closing its window releases the WebView.
    internal sealed class ChatGptBrowserBridge : IDisposable
    {
        readonly string directory;
        ChatGptBrowserSession session;
        bool disposed;
        string status="请先打开 ChatGPT 网页窗口。";
        public ChatGptBrowserBridge(string profileDirectory){directory=profileDirectory;}
        internal static bool TryConversation(string raw,out string canonical)
        {return ChatGptBrowserRoutes.TryConversation(raw,out canonical);}
        internal string CurrentConversation {get{return session==null?null:session.CurrentConversation;}}
        internal bool IsWindowOpen {get{return session!=null && session.IsWindowOpen;}}
        internal void Open(string url)
        {
            if(disposed)return;
            try{
                // Keep the remaining desktop features available in an incomplete portable
                // installation. This type itself has no managed WebView2 signatures.
                string folder=AppDomain.CurrentDomain.BaseDirectory;
                if(!File.Exists(Path.Combine(folder,"Microsoft.Web.WebView2.Core.dll")) ||
                    !File.Exists(Path.Combine(folder,"Microsoft.Web.WebView2.Wpf.dll"))){
                    status="网页组件不完整，请重新解压完整的桌宠安装包。";return;
                }
                if(session==null)session=new ChatGptBrowserSession(directory);
                session.Open(url);
            }catch(Exception e){status="无法打开网页组件，请检查桌宠安装包与 WebView2 Runtime。"+e.GetType().Name;}
        }
        internal Task<ChatGptBrowserSnapshot> ReadAsync(string url)
        {return session!=null?session.ReadAsync(url):Task.FromResult(new ChatGptBrowserSnapshot{Status=status});}
        internal Task<ChatGptBrowserDelivery> SendAsync(string url,string message)
        {return session!=null?session.SendAsync(url,message):Task.FromResult(new ChatGptBrowserDelivery{Status=status});}
        internal void ClearDeliveryGuard(){if(session!=null)session.ClearDeliveryGuard();}
        public void Dispose(){disposed=true;if(session!=null)session.Dispose();session=null;}
    }
    internal static class ChatGptBrowserRoutes
    {
        static readonly Regex Route = new Regex(@"^/(?:g/[a-zA-Z0-9_-]+/)?c/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}/?$", RegexOptions.CultureInvariant);
        internal static bool TryConversation(string raw,out string canonical)
        {
            canonical=null;
            Uri u;
            if (!Uri.TryCreate(raw, UriKind.Absolute,out u) || u.Scheme!="https" || u.Host!="chatgpt.com" ||
                !u.IsDefaultPort || !string.IsNullOrEmpty(u.UserInfo) || !Route.IsMatch(u.AbsolutePath)) return false;
            canonical="https://chatgpt.com"+u.AbsolutePath.TrimEnd('/');
            return true;
        }
    }
    internal sealed class ChatGptBrowserSession : IDisposable
    {
        readonly string profile;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 4000000 };
        Window window;
        WebView2 web;
        TextBlock address;
        string desired, lastRoute, status = "请先打开 ChatGPT 网页窗口。";
        bool disposed, loaded, needsFreshDocument, sending;
        long generation, document, pendingDocument;
        string pendingRoute, pendingText;
        HashSet<string> pendingIds;
        internal ChatGptBrowserSession(string profileDirectory)
        {
            profile = Path.Combine(profileDirectory,"ChatGPT-WebView");
        }
        internal static bool TryConversation(string raw,out string canonical)
        {return ChatGptBrowserRoutes.TryConversation(raw,out canonical);}
        internal string CurrentConversation
        {
            get {string link; return web!=null && web.CoreWebView2!=null && TryConversation(web.CoreWebView2.Source,out link)?link:null;}
        }
        internal bool IsWindowOpen {get{return window!=null;}}
        internal void Open(string url)
        {
            if(disposed)return;
            string link;
            if(!TryConversation(url,out link)){
                if(url!="https://chatgpt.com/" && url!="https://chatgpt.com")return;
                link="https://chatgpt.com/";
            }
            if(window!=null){
                desired=link;
                if(web.CoreWebView2!=null && link!=CurrentConversation && (link!="https://chatgpt.com/" || web.CoreWebView2.Source!=link))
                    web.CoreWebView2.Navigate(link);
                if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
                window.Show();window.Activate();return;
            }
            desired=link;
            var panel=new DockPanel();
            var bar=new DockPanel {Margin=new Thickness(12,6,12,6)};
            var refresh=new Button {Content="刷新网页",Padding=new Thickness(9,3,9,3)};
            refresh.Click+=delegate {if(web!=null && web.CoreWebView2!=null)web.Reload();};
            DockPanel.SetDock(refresh,Dock.Right);bar.Children.Add(refresh);
            address=new TextBlock {Text="正在打开 ChatGPT…",VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
            bar.Children.Add(address);DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
            var view=new WebView2();
            web=view;panel.Children.Add(view);
            window=new Window {Title="ChatGPT · 龙娘专属对话",Width=920,Height=720,MinWidth=420,MinHeight=380,
                FontFamily=new FontFamily("Microsoft YaHei UI"),WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=panel};
            window.Closed+=delegate {
                generation++;loaded=false;needsFreshDocument=false;lastRoute=null;
                window=null;web=null;address=null;view.Dispose();
                status="网页窗口已关闭，重新打开即可继续同步。";
            };
            status="正在初始化 ChatGPT 网页窗口。";window.Show();
            Initialize(view);
        }
        async void Initialize(WebView2 view)
        {
            try {
                var env=await CoreWebView2Environment.CreateAsync(null,profile);
                if(web!=view)return;
                await view.EnsureCoreWebView2Async(env);
                if(web!=view)return;
                var core=view.CoreWebView2;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsWebMessageEnabled=false;
                core.NavigationStarting+=(s,e)=>{
                    Uri uri;
                    if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out uri) || uri.Scheme!="https"){e.Cancel=true;return;}
                    loaded=false;generation++;status="正在载入网页。";
                };
                core.SourceChanged+=(s,e)=>{
                    string now=CurrentConversation;
                    if(e.IsNewDocument)document++;
                    if(now!=lastRoute || e.IsNewDocument){generation++;needsFreshDocument=!e.IsNewDocument;}
                    lastRoute=now;
                    Uri visible;
                    if(address!=null && Uri.TryCreate(core.Source,UriKind.Absolute,out visible))
                        address.Text=now ?? visible.GetLeftPart(UriPartial.Authority);
                };
                core.NavigationCompleted+=(s,e)=>{
                    loaded=e.IsSuccess;
                    status=loaded?"查看网页中的聊天内容。":"网页载入失败（"+e.WebErrorStatus+"），请检查网络后点击刷新网页。";
                    if(!loaded && address!=null)address.Text=status;
                };
                core.ProcessFailed+=(s,e)=>{if(web==view && e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited){
                    loaded=false;status="网页运行时已退出。请关闭并重新打开网页窗口。";if(address!=null)address.Text=status;
                }};
                core.Navigate(desired);
            }catch(Exception ex){
                if(web!=view)return;
                loaded=false;status="无法启动网页窗口，请检查 Microsoft Edge WebView2 Runtime。"+ex.GetType().Name;
                address.Text=status;
            }
        }
        public sealed class PageResult
        {
            public string state {get;set;}
            public bool busy {get;set;}
            public List<SharedLine> lines {get;set;}
        }
        async Task<PageResult> Execute(string url,string op,string input)
        {
            string target;
            if(!TryConversation(url,out target) || CurrentConversation!=target || !loaded || web==null || web.CoreWebView2==null)
                return new PageResult {state="elsewhere"};
            // SPA navigation can change the address before the old transcript disappears.
            // A full load of the selected URL removes that old DOM before inspecting it.
            if(needsFreshDocument){
                needsFreshDocument=false;loaded=false;web.Reload();return new PageResult {state="loading"};
            }
            long stamp=generation;
            var value=await web.CoreWebView2.ExecuteScriptAsync(ChatGptBrowserPage.Script(target,op,input));
            if(stamp!=generation || CurrentConversation!=target)return new PageResult {state="navigated"};
            return json.Deserialize<PageResult>(value) ?? new PageResult {state="unsupported"};
        }
        internal async Task<ChatGptBrowserSnapshot> ReadAsync(string boundUrl)
        {
            var snapshot=new ChatGptBrowserSnapshot {Status=status};
            if(web==null || web.CoreWebView2==null || !loaded)return snapshot;
            string canonical;
            if(!TryConversation(boundUrl,out canonical) || CurrentConversation!=canonical){
                snapshot.Status="请在专属网页窗口登录，并打开绑定的那一条聊天。";return snapshot;
            }
            try {
                var page=await Execute(canonical,"read",null);
                if(page.state!="ready" && page.state!="readonly"){
                    snapshot.Status="尚未读到此对话。请在网页确认登录、聊天权限和载入状态。";return snapshot;
                }
                snapshot.Messages=page.lines ?? new List<SharedLine>();
                snapshot.Ready=page.state=="ready";snapshot.Generating=page.busy;
                snapshot.Status=page.busy?"ChatGPT 正在生成回复。":snapshot.Ready?"已同步此 ChatGPT 网页对话。":"已读取聊天，网页当前没有可用输入框。";
            }catch(Exception){snapshot.Status="网页暂时无法读取，请查看专属窗口或刷新网页。";}
            return snapshot;
        }
        static string Normal(string value){return (value??"").Replace("\r\n","\n").Replace('\r','\n').Replace('\u00A0',' ').Trim();}
        bool Acknowledged(ChatGptBrowserSnapshot current)
        {
            if(pendingIds==null)return false;
            int user=current.Messages.FindLastIndex(m=>m.Role=="user" && !pendingIds.Contains(m.Id) && Normal(m.Text)==Normal(pendingText));
            if(user<0)return false;
            // The website can draw a user's bubble optimistically while offline.
            // A fresh document loading that turn, or its assistant's actual content,
            // is stronger evidence than the local bubble or the stop button.
            if(document!=pendingDocument)return true;
            return user+1<current.Messages.Count && current.Messages[user+1].Role=="assistant" &&
                !pendingIds.Contains(current.Messages[user+1].Id) && !string.IsNullOrWhiteSpace(current.Messages[user+1].Text);
        }
        void ForgetPending(){pendingRoute=null;pendingText=null;pendingIds=null;}
        internal void ClearDeliveryGuard(){ForgetPending();}
        static ChatGptBrowserDelivery Delivery(string text,bool submitted=false,bool confirmed=false)
        {return new ChatGptBrowserDelivery{Status=text,Submitted=submitted,Confirmed=confirmed};}
        internal async Task<ChatGptBrowserDelivery> SendAsync(string boundUrl,string message)
        {
            string canonical;
            if(!TryConversation(boundUrl,out canonical) || string.IsNullOrWhiteSpace(message) || message.Length>20000)
                return Delivery("请填写有效的个人聊天链接和 1 至 20000 字的消息。");
            if(sending)return Delivery("上一条消息仍在处理，请稍候。");
            sending=true;
            bool clickIssued=false;
            try {
                var before=await ReadAsync(canonical);
                if(!before.Ready || before.Generating)return Delivery(before.Status);
                if(pendingRoute==canonical){
                    bool same=Normal(pendingText)==Normal(message);
                    if(Acknowledged(before)){
                        ForgetPending();if(same)return Delivery("这条消息已在原聊天得到确认。",true,true);
                    }else if(same)return Delivery("上次已尝试提交，请先在网页核对，桌宠不会重复点击。",true);
                }
                var prepared=await Execute(canonical,"prepare",message);
                if(prepared.state!="prepared")return Delivery(Describe(prepared.state));
                // React can enable the submit control on the next paint. No click has
                // happened while we wait. Recheck the draft on every evaluation.
                PageResult clicked=null;
                var ids=new HashSet<string>(before.Messages.Select(m=>m.Id));
                var originalDocument=document;
                for(int n=0;n<8;n++){
                    await Task.Delay(180);
                    clickIssued=true;
                    clicked=await Execute(canonical,"click",message);
                    if(clicked.state=="clicked" || clicked.state=="navigated")break;
                    clickIssued=false;
                    if(clicked.state!="noButton")break;
                }
                if(!clickIssued)return Delivery(Describe(clicked==null?"unavailable":clicked.state));
                pendingRoute=canonical;pendingText=message;pendingIds=ids;pendingDocument=originalDocument;
                for(int n=0;n<16;n++){
                    await Task.Delay(400);
                    if(disposed || CurrentConversation!=canonical)break;
                    if(Acknowledged(await ReadAsync(canonical))){
                        ForgetPending();return Delivery("这条消息已在原聊天得到确认。",true,true);
                    }
                }
                return Delivery("已点击发送，尚未确认 ChatGPT 收到。请在原聊天核对。",true);
            }catch(Exception){
                if(clickIssued && pendingRoute!=canonical){pendingRoute=canonical;pendingText=message;pendingIds=null;}
                return Delivery(clickIssued?"提交后网页中断，请在原聊天核对这条消息。":"暂时不能操作网页，请打开网页查看输入框。",clickIssued);
            }finally{sending=false;}
        }
        static string Describe(string state)
        {
            switch(state){
                case "draft":case "changed":return "网页输入框已有草稿或内容已改变，请先在网页确认。";
                case "attachment":return "网页草稿带有附件，请先在网页处理附件。";
                case "busy":return "ChatGPT 正在回复，请等这次生成结束。";
                case "noButton":return "消息保留在网页草稿中，发送按钮尚不可用。";
                case "elsewhere":case "navigated":return "网页已离开绑定的对话，请打开原聊天。";
                default:return "网页当前无法提交，请查看登录状态和网页输入框。";
            }
        }
        public void Dispose(){disposed=true;if(window!=null)window.Close();ForgetPending();}
    }
}
