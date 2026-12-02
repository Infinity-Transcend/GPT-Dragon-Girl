using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Lunaria
{
    internal sealed class NativeInstantSurface
    {
        static readonly string[] ChatEditors = { "询问 ChatGPT", "询问ChatGPT", "问问 ChatGPT", "给 ChatGPT 发送消息", "Ask ChatGPT", "Ask anything", "Message ChatGPT" };
        static readonly string[] InstantNames = { "即时", "Instant", "模式：即时", "Mode: Instant", "模型：即时", "Model: Instant" };
        static readonly string[] ModeNames = { "即时", "Instant", "自动", "Auto", "深度思考", "思考", "Thinking", "Pro", "模式：即时", "Mode: Instant", "模型：即时", "Model: Instant" };
        static readonly string[] Pickers = { "选择 ChatGPT 模型", "Select ChatGPT model", "Choose ChatGPT model", "Select a ChatGPT model" };
        static readonly string[] Welcome = { "今天有什么安排？","随时可以开始。", "随时可以开始", "准备好了就开始吧。", "准备好时就开始吧。", "有什么可以帮忙的？", "Ready when you are.", "Ready when you are", "Where should we begin?", "What can I help with?", "What's on the agenda today?" };
        static readonly string[] UserHeaders = { "你说", "你说：", "你说:", "您说", "您说：", "您说:", "你说过：", "You said", "You said:", "Your message", "你的消息" };
        static readonly string[] BotHeaders = { "ChatGPT 说", "ChatGPT 说：", "ChatGPT 说:", "ChatGPT 说了：", "ChatGPT said", "ChatGPT said:", "ChatGPT 的回复", "ChatGPT response" };
        static readonly string[] UserActions = { "编辑消息", "编辑提示", "Edit message", "Edit prompt" };
        static readonly string[] BotActions = { "赞同回复", "不赞同回复", "好评", "差评", "Good response", "Bad response", "Read aloud", "朗读" };
        static readonly string[] BusyNames = { "停止", "停止回复", "停止生成", "Stop", "Stop generating", "Stop response", "Stop streaming" };
        static readonly string[] SendNames = { "发送", "发送消息", "发送提示", "发送提示词", "发送提示语", "Send", "Send message", "Send prompt", "Submit prompt" };
        static readonly string[] WorkNames = { "帮我批准", "重试加载模型", "权限", "加入队列", "Approve for me", "Retry loading models", "Add to queue", "Steer" };
        static readonly TreeWalker Walker = TreeWalker.ControlViewWalker;
        internal AutomationElement Document, Editor, Composer, ModelPicker;
        internal IntPtr Window;
        internal bool Instant;

        internal static string Normal(string text) { return (text ?? "").Replace("\r\n", "\n").Replace('\r','\n').Replace('\u00a0',' ').Trim(); }
        internal static Condition OfType(ControlType type) { return new PropertyCondition(AutomationElement.ControlTypeProperty,type); }
        static Condition Names(IEnumerable<string> values)
        {
            var names = values.Distinct().Select(v => (Condition)new PropertyCondition(AutomationElement.NameProperty, v, PropertyConditionFlags.IgnoreCase)).ToArray();
            return names.Length == 1 ? names[0] : new OrCondition(names);
        }
        static bool EqualsName(string input, string[] values) { return values.Contains(Normal(input),StringComparer.OrdinalIgnoreCase); }
        static Condition Visible { get { return new PropertyCondition(AutomationElement.IsOffscreenProperty, false); } }
        static bool Same(AutomationElement a,AutomationElement b) { return a != null && b != null && Automation.Compare(a,b); }
        static AutomationElement SingleButton(AutomationElement group,string[] names)
        {
            var matches=group.FindAll(TreeScope.Descendants,new AndCondition(Visible,
                new OrCondition(OfType(ControlType.Button),OfType(ControlType.ComboBox)),Names(names)));
            if(matches.Count==1)return matches[0];
            if(matches.Count>1)return null;
            // Some localized icon buttons expose their label as a child text node.
            var labels=group.FindAll(TreeScope.Descendants,new AndCondition(Visible,OfType(ControlType.Text),Names(names)));
            if(labels.Count!=1)return null;
            var current=Walker.GetParent(labels[0]);
            for(int i=0;current!=null && i<3 && !Same(current,group);i++,current=Walker.GetParent(current)) {
                var t=current.Current.ControlType;
                if(t==ControlType.Button || t==ControlType.ComboBox)return current;
            }
            return null;
        }

        internal static NativeInstantSurface Inspect(AutomationElement doc)
        {
            NativeInstantSurface found=null;
            foreach(AutomationElement edit in doc.FindAll(TreeScope.Descendants,new AndCondition(Visible,OfType(ControlType.Edit))))
            {
                bool chatField=EqualsName(edit.Current.Name, ChatEditors) || edit.Current.AutomationId=="prompt-textarea" ||
                    EqualsName(edit.Current.HelpText,ChatEditors);
                var group=Walker.GetParent(edit);
                for(int depth=0;group!=null && depth<10 && !Same(group,doc);depth++,group=Walker.GetParent(group)) {
                    var picker=SingleButton(group,Pickers);
                    if(picker==null && SingleButton(group,ModeNames)==null)continue;
                    // A transcript can itself mention Instant or Ask ChatGPT. Only a
                    // non-document composer containing exactly one edit qualifies.
                    if(group.FindAll(TreeScope.Descendants,new AndCondition(Visible,OfType(ControlType.Edit))).Count!=1)break;
                    if(!chatField && group.FindFirst(TreeScope.Descendants,new AndCondition(OfType(ControlType.Text),Names(ChatEditors)))==null)break;
                    if(group.FindFirst(TreeScope.Descendants,new AndCondition(Visible,OfType(ControlType.Button),Names(WorkNames)))!=null)break;
                    if(found!=null)return null;
                    found=new NativeInstantSurface { Document=doc,Editor=edit,Composer=group,ModelPicker=picker,Instant=SingleButton(group,InstantNames)!=null };
                    break;
                }
            }
            return found;
        }
        internal bool SameSurface(NativeInstantSurface other)
        { return other!=null && Window==other.Window && Same(Document,other.Document) && Same(Editor,other.Editor); }

        internal ValuePattern Field()
        {
            object p;
            return Editor.TryGetCurrentPattern(ValuePattern.Pattern,out p) && !((ValuePattern)p).Current.IsReadOnly ? (ValuePattern)p : null;
        }
        internal bool EmptyDraft(ValuePattern draft)
        {
            string text=Normal(draft.Current.Value);
            if(text.Length==0)return true;
            if(!EqualsName(text,ChatEditors) || text!=Editor.Current.Name || SendButton()!=null)return false;
            var children=Editor.FindAll(TreeScope.Children,Condition.TrueCondition);
            // Chromium includes the empty hint in ValuePattern and TextPattern.
            // The trailing break and the empty-state voice button distinguish this
            // from a person literally typing the placeholder as their message.
            return children.Count==2 && children[0].Current.ControlType==ControlType.Text &&
                children[0].Current.Name==text && children[1].Current.ClassName=="ProseMirror-trailingBreak" &&
                SingleButton(Composer,new[]{"开始语音","开启语音模式","Start voice","Start voice mode","Use voice mode"})!=null;
        }
        internal InvokePattern SendButton()
        {
            var send=SingleButton(Composer,SendNames);
            object p;
            return send!=null && send.Current.IsEnabled && send.TryGetCurrentPattern(InvokePattern.Pattern,out p) ? (InvokePattern)p : null;
        }
        internal bool Busy() { return SingleButton(Composer,BusyNames)!=null; }
        internal static bool IsInstantStatus(string s)
        {
            return Regex.IsMatch(Normal(s),@"^(?:即时[，,]\s*第\s*1\s*项[，,]\s*共\s*[1-9]\d?\s*项[。.]?|Instant,\s*(?:item\s*)?1\s*(?:of|/)\s*[1-9]\d?\.?)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }
        internal bool ConfirmsInstant()
        {
            if(Instant)return true;
            object pattern;
            if(ModelPicker==null || !ModelPicker.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pattern))return false;
            var picker=(ExpandCollapsePattern)pattern;
            bool opened=false;
            try {
                var stateBefore=picker.Current.ExpandCollapseState;
                if(stateBefore==ExpandCollapseState.Collapsed)picker.Expand();
                else if(stateBefore!=ExpandCollapseState.Expanded)return false;
                opened=true;
                for(int i=0;i<8;i++) {
                    Thread.Sleep(65);
                    // In the unified desktop client the collapsed button is named
                    // “选择 ChatGPT 模型”. Its opened effort menu exposes a live status
                    // announcing the actual selected level, e.g. “即时，第 1 项，共 5 项。”
                    var items=Document.FindAll(TreeScope.Descendants,new AndCondition(Visible,OfType(ControlType.MenuItem),Names(new[]{"强度","Intensity","Effort"})));
                    if(items.Count!=1)continue;
                    var group=Walker.GetParent(items[0]);
                    if(group==null || Same(group,Document))return false;
                    foreach(AutomationElement state in group.FindAll(TreeScope.Descendants,OfType(ControlType.StatusBar))) {
                        if(IsInstantStatus(state.Current.Name))return true;
                        foreach(AutomationElement label in state.FindAll(TreeScope.Descendants,OfType(ControlType.Text)))
                            if(IsInstantStatus(label.Current.Name))return true;
                    }
                    // Some Chromium versions put the screen-reader text next to a
                    // status node. Require the entire localized selection announcement.
                    foreach(AutomationElement label in group.FindAll(TreeScope.Descendants,OfType(ControlType.Text)))
                        if(IsInstantStatus(label.Current.Name))return true;
                    return false;
                }
                return false;
            }finally{
                if(opened){
                    var fresh=SingleButton(Composer,Pickers);
                    object live;
                    if(fresh!=null && fresh.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out live)) {
                        var dropdown=(ExpandCollapsePattern)live;
                        if(dropdown.Current.ExpandCollapseState==ExpandCollapseState.Expanded)dropdown.Collapse();
                    }
                }
            }
        }
        internal bool HasAttachment()
        {
            // The button that opens the attachment picker is present even when empty.
            foreach(AutomationElement button in Composer.FindAll(TreeScope.Descendants,OfType(ControlType.Button))) {
                var name=button.Current.Name??"";
                if(new[]{"移除附件","移除文件","删除附件","删除文件","移除图片","删除图片","Remove attachment","Remove file","Remove image","Remove upload","Delete attachment"}
                    .Any(s=>name.StartsWith(s,StringComparison.OrdinalIgnoreCase)))return true;
            }
            return false;
        }
        internal bool IsBlankHome()
        {
            if(Document.FindFirst(TreeScope.Descendants,new AndCondition(Visible,Names(Welcome)))==null)return false;
            // The new-chat page has no authored turns. A matching welcome sentence
            // inside an existing conversation cannot qualify as a blank home.
            return Document.FindFirst(TreeScope.Descendants,Names(UserHeaders.Concat(BotHeaders).Concat(UserActions)))==null
                && PublicConversationUrl()==null;
        }

        internal string PublicConversationUrl()
        {
            object v;
            string result;
            if(!Document.TryGetCurrentPattern(ValuePattern.Pattern,out v))return null;
            return ChatGptBrowserRoutes.TryConversation(((ValuePattern)v).Current.Value,out result)?result:null;
        }
        static bool RoomTitle(string name,string code)
        {
            string title=NativeInstantChatBridge.PairingTitle(code);
            return new[]{title,title+" - ChatGPT",title+" | ChatGPT","ChatGPT - "+title}.Contains(Normal(name),StringComparer.Ordinal);
        }
        internal static IEnumerable<string> PairingWireNames(string code,string pairingName)
        {
            if(!NativeInstantChatBridge.IsPairingCode(code))yield break;
            yield return NativeInstantChatBridge.Marker(code);
            foreach(string intro in NativeInstantChatBridge.PairingIntros(code,pairingName))
                foreach(string text in new[]{intro,intro+"\n你好，打个招呼吧"})
                    foreach(string separator in new[]{"\n","\r\n"," ","\r",""})
                        yield return text.Replace("\n",separator);
        }

        internal bool IsBound(string code,string rememberedRoute,string pairingName)
        {
            if(!NativeInstantChatBridge.IsPairingCode(code))return false;
            if(rememberedRoute!=null && string.Equals(rememberedRoute,PublicConversationUrl(),StringComparison.Ordinal))return true;
            if(RoomTitle(Document.Current.Name,code))return true;

            var transcript=Transcript();
            if(transcript!=null) {
                var variants=PairingWireNames(code,pairingName).ToArray();
                // Match only a known wire message. This query does not retrieve the
                // content of any unpaired conversation while looking for the marker.
                var hits=transcript.FindAll(TreeScope.Descendants,new AndCondition(OfType(ControlType.Text),Names(variants)));
                foreach(AutomationElement hit in hits) {
                    if(FlatAuthorBefore(hit)=="user")return true;
                }
            }
            return false;
        }

        AutomationElement Transcript()
        {
            var matches=Document.FindAll(TreeScope.Descendants,new AndCondition(OfType(ControlType.Group),Names(new[]{"对话","Conversation","Conversation thread"})));
            return matches.Count==1 ? matches[0] : null;
        }
        static string HeadingRole(string name,string css)
        {
            if(!(css??"").Split(' ').Contains("sr-only"))return null;
            return EqualsName(name,UserHeaders)?"user":EqualsName(name,BotHeaders)?"assistant":null;
        }
        static string FlatAuthorBefore(AutomationElement text)
        {
            for(var e=Walker.GetPreviousSibling(text);e!=null;e=Walker.GetPreviousSibling(e)) {
                var type=e.Current.ControlType;
                if(type==ControlType.Button || type==ControlType.Edit)break;
                var role=HeadingRole(e.Current.Name,e.Current.ClassName);
                if(role!=null)return role;
            }
            return null;
        }

        List<SharedLine> FlatRows(AutomationElement transcript)
        {
            var cache=new CacheRequest();
            cache.Add(AutomationElement.NameProperty);cache.Add(AutomationElement.ClassNameProperty);cache.Add(AutomationElement.ControlTypeProperty);
            AutomationElementCollection all;
            using(cache.Activate())all=transcript.FindAll(TreeScope.Descendants,Condition.TrueCondition);
            var nodes=new List<Part>();
            foreach(AutomationElement element in all) {
                var cached=element.Cached;
                nodes.Add(new Part { ControlType=cached.ControlType,Name=cached.Name,ClassName=cached.ClassName,
                    Composer=cached.ControlType==ControlType.Group && Same(element,Composer) });
            }
            return ParseTranscript(nodes);
        }
        internal sealed class Part
        {
            internal ControlType ControlType;
            internal string Name,ClassName;
            internal bool Composer;
        }
        internal static List<SharedLine> ParseTranscript(IEnumerable<Part> parts)
        {
            var rows=new List<SharedLine>();
            var seen=new Dictionary<string,int>();
            // The unified app exposes the author, paragraphs and toolbar as siblings
            // of the named transcript in accessibility reading order.
            string role=null;
            var body=new List<string>();
            Action finish=delegate {
                if(role!=null && body.Count!=0) {
                    string value=string.Join("\n",body);
                    string signature;
                    using(var sha=SHA256.Create())signature=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(role+"\n"+value)));
                    int occurrence;seen.TryGetValue(signature,out occurrence);seen[signature]=occurrence+1;
                    rows.Add(new SharedLine{Id="instant-"+signature+"-"+occurrence,Role=role,Text=value});
                }
                role=null;body.Clear();
            };
            foreach(var e in parts) {
                if(e.ControlType==ControlType.Edit || e.Composer){finish();break;}
                string css=e.ClassName??"";
                var next=e.ControlType==ControlType.Text?HeadingRole(e.Name,css):null;
                if(next!=null){finish();role=next;continue;}
                if(role==null)continue;
                if(e.ControlType==ControlType.Button && (EqualsName(e.Name,UserActions) || EqualsName(e.Name,BotActions) ||
                    EqualsName(e.Name,new[]{"复制消息","复制","Copy message","Copy","共享提示","反馈"}))) {finish();continue;}
                if(e.ControlType!=ControlType.Text || css.Split(' ').Contains("sr-only"))continue;
                string chunk=Normal(e.Name);if(chunk.Length>0)body.Add(chunk);
            }
            finish();
            return rows;
        }

        List<SharedLine> Rows()
        {
            var transcript=Transcript();
            return transcript==null?new List<SharedLine>():FlatRows(transcript);
        }
        // Chromium may divide paragraphs into multiple accessible text nodes.
        static string Compact(string s) { return string.Join(" ",Normal(s).Split((char[])null,StringSplitOptions.RemoveEmptyEntries)); }
        internal int CountUserTurns(string wire)
        { return Rows().Count(x=>x.Role=="user" && Compact(x.Text)==Compact(wire)); }
        internal List<SharedLine> ReadMessages(string code,string pairingName)
        {
            return DisplayMessages(Rows(),code,pairingName);
        }
        internal static List<SharedLine> DisplayMessages(List<SharedLine> rows,string code,string pairingName=PetState.DefaultName)
        {
            var intros=NativeInstantChatBridge.PairingIntros(code,pairingName).ToArray();
            foreach(var line in rows.Where(r=>r.Role=="user")) {
                string value=Normal(line.Text);
                var intro=Array.Find(intros,p=>value==p || value.StartsWith(p+"\n",StringComparison.Ordinal));
                if(intro!=null)line.Text=Normal(value.Substring(intro.Length));
            }
            var visible=rows.Where(r=>r.Text.Length>0).ToList();
            return visible.Skip(Math.Max(0,visible.Count-80)).ToList();
        }
    }
}
