using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace Lunaria
{
    // An accessibility client of the separately running Windows app. The caller runs
    // these methods off its dispatcher. No contact with either model API is needed.
    internal static class NativeInstantChatBridge
    {
        static readonly object Gate = new object();
        static readonly Dictionary<string,string> Routes = new Dictionary<string,string>();
        internal static string NewPairingCode() { return Guid.NewGuid().ToString("N"); }
        internal static bool IsPairingCode(string code)
        {
            Guid key;
            return code != null && code.Length == 32 && Guid.TryParseExact(code, "N", out key) && key != Guid.Empty;
        }
        internal static string PairingTitle(string code) { return "GPT龙娘 · " + code; }
        internal static string Marker(string code) { return "GPT龙娘的桌宠信笺 · " + code; }
        internal static string PairingPrompt(string code, string pairingName=PetState.DefaultName,bool mature=false)
        {
            if (!IsPairingCode(code)) return "";
            string introduction=Marker(code) + "\n这是我们的桌宠专属普通聊天。你的名字是「"+pairingName+"」。";
            // These exact introductions also locate previously paired chats after a restart.
            return introduction+(mature ? "当前是成熟形态。你是银发白角、浅紫龙翼的成年龙女，温婉端庄，说自然的现代口语，亲近而有主见。请按这段相处的节奏，轻轻向我问好。" :
                "你是一位银白长发、浅紫龙翼、温柔又有点腼腆的龙娘。请自然地用中文和我聊天，亲近而尊重我的节奏，偶尔写一个很轻的小动作。");
        }

        internal static IEnumerable<string> PairingIntros(string code,string pairingName)
        {
            if(!IsPairingCode(code))yield break;
            yield return PairingPrompt(code,pairingName,false);
            yield return PairingPrompt(code,pairingName,true);
        }

        internal static string Open()
        {
            try {
                Process.Start(new ProcessStartInfo("explorer.exe", @"shell:AppsFolder\" + DesktopComposer.AppId) { UseShellExecute = true });
                return "已请求打开 ChatGPT 桌面端。请选择「聊天」，在专属对话的输入框旁选择「即时」。";
            } catch { return "未能打开 ChatGPT 桌面端，请从 Windows 开始菜单打开。"; }
        }

        static List<IntPtr> Windows()
        {
            var result = new List<IntPtr>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr unused) {
                if (IsWindowVisible(hwnd) && !IsIconic(hwnd) && DesktopComposer.IsOfficialApp(hwnd)) result.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return result;
        }

        static NativeInstantSurface Find(string code, bool blank, out string reason,string pairingName)
        {
            reason = "请在桌面端打开专属普通聊天，并在输入框旁选择「即时」。";
            NativeInstantSurface match = null;
            if (!IsPairingCode(code)) { reason = "请先在桌宠设置中生成配对码。"; return null; }
            string route;
            Routes.TryGetValue(code, out route);
            foreach (var hwnd in Windows())
            {
                var root = AutomationElement.FromHandle(hwnd);
                foreach (AutomationElement doc in root.FindAll(TreeScope.Descendants, NativeInstantSurface.OfType(ControlType.Document)))
                {
                    var surface = NativeInstantSurface.Inspect(doc);
                    if (surface == null) continue;
                    if (!surface.Instant && surface.ModelPicker==null) { reason = "已找到普通聊天。请在输入框旁的模式菜单中选择「即时」。"; continue; }
                    if (blank ? !surface.IsBlankHome() : !surface.IsBound(code, route,pairingName))
                    {
                        reason = blank ? "请在「聊天」中打开一个全新的空白即时对话，再点配对。" :
                            "普通即时聊天已打开。请选择已配对的聊天，或在全新聊天中完成首次配对。";
                        continue;
                    }
                    if (match != null) { reason = "发现多个符合条件的普通聊天窗口，请只保留一个目标窗口可见。"; return null; }
                    surface.Window = hwnd;
                    match = surface;
                }
            }
            return match;
        }

        internal static ChatGptBrowserSnapshot Read(string code,string pairingName=PetState.DefaultName)
        {
            lock (Gate) try
            {
                string reason;
                var surface = Find(code, false, out reason,pairingName);
                if (surface == null) return new ChatGptBrowserSnapshot { Status = reason };
                RememberRoute(code, surface);
                var messages = surface.ReadMessages(code,pairingName);
                return new ChatGptBrowserSnapshot { Ready = true, Generating = surface.Busy(), Messages = messages,
                    Status = messages.Count == 0 ? "已识别专属普通聊天，等待可读取的对话。" : "已同步专属普通聊天，发送时核对「即时」。" };
            }
            catch (Exception) { return new ChatGptBrowserSnapshot { Status = "桌面聊天界面正在变化，请稍后再连接。"}; }
        }

        static void RememberRoute(string code, NativeInstantSurface s)
        {
            string canonical = s.PublicConversationUrl();
            if (canonical != null) Routes[code] = canonical;
        }

        internal static ChatGptBrowserDelivery Send(string code, string message,string pairingName=PetState.DefaultName) { return Deliver(code, message, false,pairingName,false); }
        internal static ChatGptBrowserDelivery PairNew(string code, string greeting,string pairingName=PetState.DefaultName,bool mature=false) { return Deliver(code, greeting, true,pairingName,mature); }

        static ChatGptBrowserDelivery Deliver(string code, string input, bool pair,string pairingName,bool mature)
        {
            lock (Gate)
            {
                var receipt = new ChatGptBrowserDelivery();
                try {
                    if (!IsPairingCode(code)) { receipt.Status = "桌宠配对码无效。"; return receipt; }
                    string message = NativeInstantSurface.Normal(input);
                    if (pair) message = PairingPrompt(code,pairingName,mature) + (message.Length == 0 ? "" : "\n" + message);
                    if (message.Length == 0) { receipt.Status = "先写下想说的话吧。"; return receipt; }
                    string why;
                    if (pair && Find(code, false, out why,pairingName) != null) { receipt.Status = "已找到这个配对码的专属普通聊天。"; return receipt; }
                    var target = Find(code, pair, out why,pairingName);
                    if (target == null) { receipt.Status = why; return receipt; }
                    if (!pair) RememberRoute(code, target);
                    ValuePattern field = target.Field();
                    if (field == null) { receipt.Status = "这个版本的普通聊天输入框暂未提供可写的辅助功能接口。"; return receipt; }
                    if (target.Busy() || target.HasAttachment() || !target.EmptyDraft(field)) {
                        receipt.Status = "原聊天正在回复，或输入区已有草稿或附件。请先在原窗口处理。"; return receipt;
                    }
                    if(!target.ConfirmsInstant()) {receipt.Status="请在这个普通聊天的模型菜单里选择「即时」，收起菜单后重试。";return receipt;}
                    var verified=Find(code,pair,out why,pairingName);
                    if(verified==null || !target.SameSurface(verified) || verified.Busy() || verified.HasAttachment() ||
                        (field=verified.Field())==null || !verified.EmptyDraft(field)) {
                        receipt.Status="原窗口或草稿在核对模式时发生变化。请检查原聊天再试。";return receipt;
                    }
                    // Establish the number of identical user turns *before* the click:
                    // an old “你好” cannot acknowledge a second submission of “你好”.
                    int before = pair ? 0 : target.CountUserTurns(message);
                    field.SetValue(message);
                    for (int tick = 0; tick < 16; tick++) {
                        Thread.Sleep(110);
                        var current = Find(code, pair, out why,pairingName);
                        if (current == null || !target.SameSurface(current) || current.HasAttachment() || current.Busy()) break;
                        var writing = current.Field();
                        if (writing == null || NativeInstantSurface.Normal(writing.Current.Value) != message) break;
                        var send = current.SendButton();
                        if (send == null) continue;
                        if(!current.ConfirmsInstant())break;
                        var final=Find(code,pair,out why,pairingName);
                        if(final==null || !current.SameSurface(final) || final.Busy() || final.HasAttachment())break;
                        var finalDraft=final.Field();
                        if(finalDraft==null || NativeInstantSurface.Normal(finalDraft.Current.Value)!=message ||
                            (send=final.SendButton())==null)break;
                        // Calling Invoke can time out after Chromium received the click.
                        // From this point onward report ambiguous delivery and never retry.
                        receipt.Submitted = true;
                        receipt.Status = "已请求提交，请在原聊天核对回执。";
                        send.Invoke();
                        for (int attempt = 0; attempt < 15; attempt++) {
                            Thread.Sleep(160);
                            var bound = Find(code, false, out why,pairingName);
                            if (bound == null || bound.Window != target.Window) continue;
                            if (bound.CountUserTurns(message) <= before) continue;
                            RememberRoute(code, bound);
                            receipt.Confirmed = true;
                            receipt.Status = pair ? "已创建桌宠的普通即时陪伴聊天。" : "已送达普通即时聊天。";
                            break;
                        }
                        return receipt;
                    }
                    receipt.Status = "没有提交。请检查原聊天的输入框和发送按钮，已填入的文字会保留。";
                } catch (Exception) {
                    if (!receipt.Submitted) receipt.Status = "聊天窗口发生变化，消息未提交。请检查原窗口草稿。";
                }
                return receipt;
            }
        }

        delegate bool WindowCallback(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowCallback callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    }
}
