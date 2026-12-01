using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace Lunaria
{
    // Only the visible, first-party Windows composer can submit through this path.
    internal static class DesktopComposer
    {
        internal const string AppId = "OpenAI.Codex_2p2nqsd0c76g0!App";
        private static readonly string[] SubmitNames = {
            "发送", "发送消息", "发送提示", "提交", "提交消息",
            "Send", "Send message", "Send prompt", "Submit", "Submit message"
        };
        private static readonly string[] BusyNames = {
            "停止", "停止生成", "停止回复", "引导", "加入队列", "排队", "跳过", "批准",
            "Stop", "Stop generating", "Stop response", "Steer", "Queue", "Skip", "Approve"
        };
        private static int working;
        private static string lastThread;
        private static AutomationElement lastDocument;
        private static readonly string[] RetryModelNames = { "重试加载模型", "重新加载模型", "Retry loading models", "Retry loading model" };

        internal static bool TrySend(string threadId, string title, string anchor, string text, out string problem)
        {
            return Run(threadId, title, anchor, text, false, out problem);
        }

        internal static bool CheckTarget(string threadId, string title, string anchor, out string problem)
        {
            return Run(threadId, title, anchor, null, true, out problem);
        }

        internal static bool TrySend(string threadId, string title, string text, out string problem)
        {
            problem = "需要先读取所绑定聊天中的一条消息，才能核对输入框。";
            return false;
        }

        private sealed class Attempt
        {
            internal volatile bool Cancelled, Staged, Submitting;
            internal string Problem;
            internal bool Sent;
        }

        private static bool Run(string id, string title, string anchor, string text, bool probe, out string problem)
        {
            Guid uuid;
            if (!Guid.TryParse(id, out uuid) || string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(anchor) || (!probe && string.IsNullOrWhiteSpace(text)))
            {
                problem = "需要有效的聊天链接、标题和一条可核对的已有消息。";
                return false;
            }
            if (Interlocked.CompareExchange(ref working, 1, 0) != 0)
            {
                problem = "桌宠正在核对上一次桌面输入，请稍候。";
                return false;
            }
            var attempt = new Attempt();
            var task = Task.Factory.StartNew(delegate
            {
                try { Transfer(uuid, title.Trim(), anchor, text, probe, attempt); }
                catch (Exception)
                {
                    attempt.Problem = Uncertain(attempt);
                }
                finally { Interlocked.Exchange(ref working, 0); }
            }, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
            if (!task.Wait(TimeSpan.FromSeconds(20)))
            {
                attempt.Cancelled = true;
                problem = Uncertain(attempt);
                return false;
            }
            problem = attempt.Problem ?? "";
            return attempt.Sent;
        }

        private static string Uncertain(Attempt a)
        {
            if (a.Submitting) return "待核对：已操作桌面发送按钮，请先查看这条聊天的回执。";
            if (a.Staged) return "消息可能已填入桌面输入框。请查看草稿并从那里发送。";
            return "未能读取 ChatGPT 桌面窗口。请打开绑定的聊天后再试。";
        }

        private sealed class Target
        {
            internal IntPtr Handle;
            internal AutomationElement Document, Editor, Toolbar;
        }

        private static void Transfer(Guid uuid, string title, string anchor, string text, bool probe, Attempt a)
        {
            Target t = FindTarget(title, anchor);
            // Reuse the already verified page only while its UIA document identity is still intact.
            // New windows and chat switches must resolve the exact bound deep link again.
            if (!probe && !a.Cancelled && (lastThread != uuid.ToString("D") || t == null || lastDocument == null ||
                !Automation.Compare(lastDocument,t.Document)))
            {
                Process.Start(new ProcessStartInfo("codex://threads/" + uuid.ToString("D")) { UseShellExecute = true });
                Thread.Sleep(550);
                t = null;
                for (int i = 0; i < 12 && !a.Cancelled && t == null; i++)
                {
                    Thread.Sleep(250);
                    t = FindTarget(title, anchor);
                }
            }
            if (t == null || a.Cancelled)
            {
                a.Problem = "请在 ChatGPT 桌面端打开绑定的聊天，并滚动到最近的对话，再从桌宠重试。";
                return;
            }
            if (probe) { a.Sent = true; return; }
            lastThread = uuid.ToString("D"); lastDocument = t.Document;
            if (FindButton(t, BusyNames) != null)
            {
                a.Problem = "正在回复：这条聊天仍有一轮回复进行中。";
                return;
            }
            object valueObject;
            if (!t.Editor.TryGetCurrentPattern(ValuePattern.Pattern, out valueObject) ||
                ((ValuePattern)valueObject).Current.IsReadOnly)
            {
                a.Problem = "当前版本的聊天输入框无法从桌宠填写。请在聊天窗口中发送。";
                return;
            }
            var value = (ValuePattern)valueObject;
            bool sameDraft = Normalize(value.Current.Value) == Normalize(text);
            if (HasAttachment(t) || (!sameDraft && !Empty(t, value)))
            {
                a.Problem = "聊天输入框已有草稿或附件。请先处理它，再从桌宠发送。";
                return;
            }
            if (IsIconic(t.Handle)) ShowWindowAsync(t.Handle, 9);
            SetForegroundWindow(t.Handle);
            if (!SameTarget(t, title, anchor) || a.Cancelled || HasAttachment(t) ||
                (sameDraft ? Normalize(value.Current.Value) != Normalize(text) : !Empty(t,value)))
            {
                a.Problem = "桌面聊天或草稿已改变，请检查后重试。";
                return;
            }
            a.Staged = true;
            if (!sameDraft) value.SetValue(text);
            bool modelFailed = false;
            for (int i = 0; i < 26 && !a.Cancelled; i++)
            {
                Thread.Sleep(150);
                // Chromium replaces contenteditable/UIA nodes during input. Read a fresh
                // tree before deciding whether a draft exists or which button submits it.
                var updated = FindTarget(title, anchor);
                if (updated == null || updated.Handle != t.Handle) continue;
                if (FindButton(updated, BusyNames) != null) break;
                modelFailed = FindButton(updated, RetryModelNames) != null;
                object currentValue;
                if (!updated.Editor.TryGetCurrentPattern(ValuePattern.Pattern, out currentValue)) continue;
                if (Normalize(((ValuePattern)currentValue).Current.Value) != Normalize(text)) continue;
                if (HasAttachment(updated)) break;
                AutomationElement submit = UniqueSubmit(updated);
                object invoke;
                if (submit == null || !submit.TryGetCurrentPattern(InvokePattern.Pattern, out invoke)) continue;
                if (!SameTarget(updated, title, anchor) || a.Cancelled) break;
                a.Submitting = true;
                if (a.Cancelled) { a.Problem = Uncertain(a); return; }
                ((InvokePattern)invoke).Invoke();
                a.Sent = true;
                return;
            }
            a.Problem = modelFailed ? "原聊天的模型选择器加载失败，发送尚未确认。请点小屋内的「重连并检查」，再重试这条草稿。" :
                "原聊天尚未出现可用发送按钮。请核对草稿，在小屋点「重连并检查」后重试。";
        }

        private static string Normalize(string value)
        {
            return (value ?? "").Replace("\r\n", "\n").TrimEnd('\r', '\n');
        }

        private static bool SameTarget(Target t, string title, string anchor)
        {
            return t.Document.Current.Name == title && HasAnchor(t.Document, anchor) &&
                !t.Editor.Current.IsOffscreen && t.Editor.Current.IsEnabled;
        }

        private static bool Empty(Target target, ValuePattern value)
        {
            string content = Normalize(value.Current.Value);
            return content.Length == 0 || EmptyPlaceholder(target.Editor, content);
        }

        private static bool HasAttachment(Target target)
        {
            // Attachments have an explicit remove button in the same composer group.
            var buttons = target.Toolbar.FindAll(TreeScope.Descendants, ByType(ControlType.Button));
            foreach (AutomationElement b in buttons)
            {
                string name = b.Current.Name ?? "";
                if (name.StartsWith("移除") || name.StartsWith("删除") ||
                    name.StartsWith("Remove", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool EmptyPlaceholder(AutomationElement editor, string content)
        {
            // Chromium exposes the ProseMirror empty hint as document text, followed
            // by a real line-break node. A hint string by itself is not proof of an empty draft.
            if (content != editor.Current.Name ||
                (content != "和 Codex 一起工作" && content != "Work with Codex")) return false;
            var children = editor.FindAll(TreeScope.Children, Condition.TrueCondition);
            return children.Count == 2 && children[0].Current.ControlType == ControlType.Text &&
                children[0].Current.Name == content && children[1].Current.ClassName == "ProseMirror-trailingBreak";
        }

        private static AutomationElement FindButton(Target t, string[] names)
        {
            return t.Toolbar.FindFirst(TreeScope.Descendants, NamedButtons(names));
        }

        private static AutomationElement UniqueSubmit(Target t)
        {
            var buttons = t.Toolbar.FindAll(TreeScope.Descendants, NamedButtons(SubmitNames));
            return buttons.Count == 1 && buttons[0].Current.IsEnabled ? buttons[0] : null;
        }

        private static Condition NamedButtons(string[] names)
        {
            var matches = new List<Condition>();
            foreach (string name in names) matches.Add(new PropertyCondition(AutomationElement.NameProperty, name));
            return new AndCondition(ByType(ControlType.Button), new OrCondition(matches.ToArray()),
                new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        }

        private static Condition ByType(ControlType type)
        {
            return new PropertyCondition(AutomationElement.ControlTypeProperty, type);
        }

        private static bool HasAnchor(AutomationElement doc, string anchor)
        {
            // Prefer a complete line to match Chromium's standalone accessible text nodes.
            foreach (string raw in Normalize(anchor).Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length < 4 || line.Length > 6000) continue;
                var text = doc.FindFirst(TreeScope.Descendants, new AndCondition(ByType(ControlType.Text),
                    new PropertyCondition(AutomationElement.NameProperty, line)));
                if (text != null) return true;
            }
            return false;
        }

        private static Target FindTarget(string title, string anchor)
        {
            var windows = new List<IntPtr>();
            EnumWindows(delegate(IntPtr w, IntPtr unused)
            {
                if (IsWindowVisible(w) && IsOfficialApp(w)) windows.Add(w);
                return true;
            }, IntPtr.Zero);
            Target found = null;
            foreach (IntPtr hwnd in windows)
            {
                var root = AutomationElement.FromHandle(hwnd);
                var doc = root.FindFirst(TreeScope.Descendants, new AndCondition(ByType(ControlType.Document),
                    new PropertyCondition(AutomationElement.AutomationIdProperty, "RootWebArea"),
                    new PropertyCondition(AutomationElement.NameProperty, title)));
                if (doc == null || !HasAnchor(doc, anchor)) continue;
                var editors = doc.FindAll(TreeScope.Descendants, new AndCondition(ByType(ControlType.Edit),
                    new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                foreach (AutomationElement editor in editors)
                {
                    var group = TreeWalker.ControlViewWalker.GetParent(editor);
                    if (group == null) continue;
                    // Composer has attachment and dictation/permissions controls. A search field does not.
                    var candidate = new Target { Handle = hwnd, Document = doc, Editor = editor, Toolbar = group };
                    if (FindButton(candidate, new[] { "添加文件等内容", "添加文件", "Add files and more", "Add files" }) == null) continue;
                    if (found != null) return null;
                    found = candidate;
                }
            }
            return found;
        }

        internal static bool IsOfficialApp(IntPtr hwnd)
        {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            IntPtr process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return false;
            try
            {
                uint length = 512;
                var id = new StringBuilder((int)length);
                return GetApplicationUserModelId(process, ref length, id) == 0 &&
                    string.Equals(id.ToString(), AppId, StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseHandle(process); }
        }

        private delegate bool WindowCallback(IntPtr hwnd, IntPtr data);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr data);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint processId);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(
            IntPtr process, ref uint length, StringBuilder applicationId);
    }
}
