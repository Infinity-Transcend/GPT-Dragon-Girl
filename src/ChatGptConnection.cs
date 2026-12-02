using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Lunaria
{
    public partial class PetState
    {
        public string ChatGptUrl="", ChatGptPendingUrl="", ChatGptPendingDraft="", ChatGptPendingAnchor="";
        public string InstantPairingName=DefaultName;
        public string InstantPairingCode="", InstantPendingTarget="", InstantPendingDraft="", InstantPendingAnchor="";
    }

    public sealed partial class Companion
    {
        readonly string browserProfileRoot;
        ChatGptBrowserBridge chatGptBrowser;
        readonly SemaphoreSlim webGate=new SemaphoreSlim(1,1);
        readonly List<SharedLine> webLines=new List<SharedLine>();
        internal Func<string,Task<ChatGptBrowserSnapshot>> ChatGptReadOverride { get; set; }
        internal Func<string,string,Task<ChatGptBrowserDelivery>> ChatGptSendOverride { get; set; }
        internal Func<string,Task<ChatGptBrowserSnapshot>> InstantReadOverride { get; set; }
        internal Func<string,string,Task<ChatGptBrowserDelivery>> InstantSendOverride { get; set; }
        bool webSending, recoveredWebDraft, hadWebHistory, webGenerating;
        DateTime nextWebRead, lastWebRead;
        string webStatus, lastFinishedWebReply;
        internal string ChatGptStatus { get { return webStatus ?? (State.Provider=="instant" ? "在 ChatGPT 桌面端打开配对的即时聊天，即可同步。" : "打开原聊天，登录后即可同步。"); } }
        internal int ChatGptRevision { get; private set; }
        internal IList<SharedLine> ChatGptLines { get { return webLines.AsReadOnly(); } }
        internal bool ChatGptBusy { get { return webSending || (webGenerating && (DateTime.UtcNow-lastWebRead).TotalSeconds<12); } }
        internal bool UsesChatGpt { get { return State.Provider=="chatgpt" || State.Provider=="instant"; } }
        internal string ChatGptTarget { get { return State.Provider=="instant" ? "instant:"+State.InstantPairingCode : State.ChatGptUrl; } }
        internal bool ChatGptPending { get { return State.Provider=="instant"
            ? State.InstantPendingTarget==ChatGptTarget && !string.IsNullOrEmpty(State.InstantPendingDraft)
            : State.Provider=="chatgpt" && State.ChatGptPendingUrl==State.ChatGptUrl && !string.IsNullOrEmpty(State.ChatGptPendingDraft); } }
        string PendingDraft { get { return State.Provider=="instant" ? State.InstantPendingDraft : State.ChatGptPendingDraft; } }
        string PendingAnchor { get { return State.Provider=="instant" ? State.InstantPendingAnchor : State.ChatGptPendingAnchor; } }
        static bool DesktopTarget(string target){return target!=null && target.StartsWith("instant:",StringComparison.Ordinal);}
        internal string CurrentChatGptConversation { get { return chatGptBrowser==null ? null : chatGptBrowser.CurrentConversation; } }
        ChatGptBrowserBridge Browser { get { return chatGptBrowser ?? (chatGptBrowser=new ChatGptBrowserBridge(browserProfileRoot)); } }

        internal static string NormalizeChatGptUrl(string raw)
        {
            string canonical;
            return ChatGptBrowserBridge.TryConversation((raw??"").Trim(),out canonical) ? canonical : null;
        }
        internal void BindChatGpt(string raw)
        {
            var url=NormalizeChatGptUrl(raw);
            if(url==null)throw new ArgumentException("请使用个人 ChatGPT 聊天的网址。");
            if(webSending || (State.Provider=="codex" && SharedBusy))throw new InvalidOperationException("当前消息正在提交，请稍后切换。");
            if(State.ChatGptUrl!=url && !string.IsNullOrEmpty(State.ChatGptPendingDraft))
                throw new InvalidOperationException("请先核对上一条 ChatGPT 消息的送达状态。");
            if(State.Provider!="chatgpt" || State.ChatGptUrl!=url)ResetChatGptView("已选好聊天。打开原聊天即可登录并同步。");
            State.Provider="chatgpt"; State.ChatGptUrl=url; nextWebRead=DateTime.MinValue; Save();
        }
        void ResetChatGptView(string status){
            webLines.Clear();ChatGptRevision++;hadWebHistory=webGenerating=recoveredWebDraft=false;
            lastFinishedWebReply=null; webStatus=status; nextWebRead=DateTime.MinValue;
        }
        internal void RememberInstantPair(string code){
            if(State.InstantPairingCode!=code){State.InstantPairingName=PetName;State.InstantPairingCode=code;}
        }
        internal void BindInstant(string code){
            if(!NativeInstantChatBridge.IsPairingCode(code))throw new ArgumentException("配对标记无效。");
            if(webSending || (State.Provider=="codex" && SharedBusy))throw new InvalidOperationException("当前消息正在提交，请稍后切换。");
            if(State.InstantPairingCode!=code && !string.IsNullOrEmpty(State.InstantPendingDraft))
                throw new InvalidOperationException("请先核对上一条即时聊天消息的送达情况。");
            if(State.Provider!="instant" || State.InstantPairingCode!=code)ResetChatGptView("请在桌面端打开已配对的普通聊天，选择「即时」。");
            RememberInstantPair(code);State.Provider="instant";Save();
        }
        internal void OpenChatGptPicker(){ Browser.Open("https://chatgpt.com/"); }
        internal void OpenChatGpt(){
            if(State.Provider=="instant"){webStatus=NativeInstantChatBridge.Open();return;}
            if(NormalizeChatGptUrl(State.ChatGptUrl)!=null)Browser.Open(State.ChatGptUrl);
        }
        bool StillBound(string url){return !quitting && UsesChatGpt && url==ChatGptTarget;}
        internal string TakeChatGptDraft(){
            if(recoveredWebDraft || webSending || !ChatGptPending)return null;
            recoveredWebDraft=true;return PendingDraft;
        }
        void SetWebPending(string target,string text,string anchor){
            if(DesktopTarget(target)){
                State.InstantPendingTarget=target;State.InstantPendingDraft=text;State.InstantPendingAnchor=anchor;
            }else{
                State.ChatGptPendingUrl=target;State.ChatGptPendingDraft=text;State.ChatGptPendingAnchor=anchor;
            }
            recoveredWebDraft=false;Save();
        }
        void ClearWebPending(string target){
            if(DesktopTarget(target))State.InstantPendingDraft=State.InstantPendingTarget=State.InstantPendingAnchor="";
            else State.ChatGptPendingDraft=State.ChatGptPendingUrl=State.ChatGptPendingAnchor="";
            recoveredWebDraft=false;Save();
        }
        internal void AcknowledgeChatGptPending(){
            if(!webSending && ChatGptPending){
                if(State.Provider=="chatgpt" && chatGptBrowser!=null)chatGptBrowser.ClearDeliveryGuard();
                ClearWebPending(ChatGptTarget);webStatus="已核对原聊天，可以继续编辑。";
            }
        }
        Task<ChatGptBrowserSnapshot> GetWebSnapshot(string url){
            if(DesktopTarget(url)){
                string code=url.Substring(8);
                return InstantReadOverride!=null ? InstantReadOverride(code) : Task.Run(()=>NativeInstantChatBridge.Read(code,State.InstantPairingName));
            }
            return ChatGptReadOverride!=null ? ChatGptReadOverride(url) : Browser.ReadAsync(url);
        }
        Task<ChatGptBrowserDelivery> DeliverChatGpt(string target,string message){
            if(DesktopTarget(target)){
                string code=target.Substring(8);
                return InstantSendOverride!=null ? InstantSendOverride(code,message) : Task.Run(()=>NativeInstantChatBridge.Send(code,message,State.InstantPairingName));
            }
            return ChatGptSendOverride!=null ? ChatGptSendOverride(target,message) : Browser.SendAsync(target,message);
        }
        async Task<ChatGptBrowserSnapshot> ReadForWebAction(string url)
        {
            if(DesktopTarget(url))return await GetWebSnapshot(url);
            bool opened=ChatGptReadOverride==null && !Browser.IsWindowOpen;
            if(opened)Browser.Open(url);
            var snapshot=await GetWebSnapshot(url);
            for(int attempt=0;opened && Browser.IsWindowOpen && StillBound(url) && !snapshot.Ready && attempt<12;attempt++){
                await Task.Delay(250);
                snapshot=await GetWebSnapshot(url);
            }
            return snapshot;
        }
        void ApplyWebSnapshot(string url,ChatGptBrowserSnapshot snapshot)
        {
            if(!StillBound(url))return;
            webStatus=snapshot.Status; lastWebRead=DateTime.UtcNow; webGenerating=snapshot.Generating;
            if(!snapshot.Ready && (snapshot.Messages==null || snapshot.Messages.Count==0))return;
            var incoming=snapshot.Messages.Where(m=>m!=null && (m.Role=="user" || m.Role=="assistant")).ToList();
            if(ChatGptPending) {
                string anchor=PendingAnchor;
                int start=string.IsNullOrEmpty(anchor) ? -1 : incoming.FindLastIndex(m=>m.Id==anchor);
                if(start>=0 || string.IsNullOrEmpty(anchor)){
                    int match=incoming.FindIndex(start+1,m=>m.Role=="user" && (PetHeaderLength(m.Text??"")>0 && UserFacingText(m.Text)==PendingDraft));
                    if(match>=0 && incoming.Count>match+1 && incoming[match+1].Role=="assistant" && !string.IsNullOrWhiteSpace(incoming[match+1].Text))ClearWebPending(url);
                }
            }
            var lines=incoming.Select(m=>new SharedLine{Id=m.Id,Role=m.Role,Text=m.Role=="user" ?UserFacingText(m.Text??""):m.Text??""}).ToList();
            var last=lines.LastOrDefault(m=>m.Role=="assistant");
            bool changed=lines.Count!=webLines.Count || !lines.Zip(webLines,(a,b)=>a.Id==b.Id && a.Role==b.Role && a.Text==b.Text).All(equal=>equal);
            if(changed){webLines.Clear();webLines.AddRange(lines);ChatGptRevision++;}
            if(last!=null && !webGenerating) {
                if(hadWebHistory && last.Id!=lastFinishedWebReply && pet!=null)
                    ChatPose(last.Text.Length>110 ? last.Text.Substring(0,108)+"…" : last.Text,"happy");
                lastFinishedWebReply=last.Id;
            }
            hadWebHistory=true;
        }
        async void PollChatGpt()
        {
            if(!UsesChatGpt || quitting || (State.Provider=="chatgpt" && chatGptBrowser==null) || DateTime.UtcNow<nextWebRead || !webGate.Wait(0))return;
            string url=ChatGptTarget;
            try {ApplyWebSnapshot(url,await GetWebSnapshot(url));}
            catch(Exception){if(StillBound(url))webStatus="暂时无法读取对话。请打开原聊天检查。";}
            finally {if(StillBound(url))nextWebRead=DateTime.UtcNow.AddSeconds(ChatGptPending || webGenerating || (studio!=null && studio.IsVisible)?3:18);webGate.Release();}
        }
        internal async Task<string> RefreshChatGptAsync()
        {
            string url=ChatGptTarget;
            await webGate.WaitAsync();
            try {
                if(!StillBound(url))return "聊天连接已切换。";
                var snapshot=await ReadForWebAction(url);
                if(!StillBound(url))return "聊天连接已切换。";
                ApplyWebSnapshot(url,snapshot);return webStatus;
            }catch(Exception){return StillBound(url) ? (webStatus="暂时无法同步，请打开原聊天。") : "聊天连接已切换。";}
            finally{webGate.Release();}
        }
        internal async Task<string> SendChatGptAsync(string text)
        {
            text=(text??"").Trim();string url=ChatGptTarget;
            if(text.Length==0 || text.Length>6000)return "请填写 1 到 6000 字的消息。";
            if(!StillBound(url))return "聊天连接已切换。";
            if(webSending || ChatGptPending)return "请先在原聊天核对上一条消息。";
            webSending=true; bool mayHaveSent=false;
            await webGate.WaitAsync();
            try {
                if(!StillBound(url))return "聊天连接已切换。";
                var snapshot=await ReadForWebAction(url);ApplyWebSnapshot(url,snapshot);
                if(!StillBound(url))return "聊天连接已切换。";
                if(!snapshot.Ready || snapshot.Generating)return webStatus=snapshot.Status;
                // Keep the character identity current even after a rename in an existing chat.
                string wire=ComposePetMessage(text,!DesktopTarget(url) && !snapshot.Messages.Any(m=>m.Role=="user" && PetHeaderLength(m.Text??"")>0),"",PetName,State.MatureForm);
                var last=snapshot.Messages.LastOrDefault();
                SetWebPending(url,text,last==null?"":last.Id);
                if(storeError){ClearWebPending(url);return "暂时无法保存送达记录，消息仍在草稿中。";}
                mayHaveSent=true;
                var delivery=await DeliverChatGpt(url,wire);
                if(!delivery.Submitted || delivery.Confirmed)ClearWebPending(url);
                if(!StillBound(url))return "聊天连接已切换。";
                webStatus=delivery.Status;
                if(delivery.Confirmed){
                    try{ApplyWebSnapshot(url,await GetWebSnapshot(url));}catch(Exception){webStatus="已收到送达回执，正在等待聊天同步。";}
                    return "";
                }
                return webStatus;
            }catch(Exception){return webStatus=mayHaveSent?"连接中断，请核对原聊天的最后一条消息。":"暂时无法连接原聊天，消息仍在草稿中。";}
            finally{webSending=false;nextWebRead=DateTime.MinValue;webGate.Release();}
        }
    }
}
