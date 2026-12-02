using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Lunaria
{
    public sealed partial class Companion
    {
        internal const string PetPrefix = "【来自GPT龙娘桌宠】\n";
        const string LegacyPetPrefix = "【来自 GPT 娘桌宠】\n";
        const string ShortAddress = "请用你的口吻接着聊。";
        readonly SemaphoreSlim sharedGate = new SemaphoreSlim(1, 1);
        ThreadReader sharedReader;
        internal delegate bool SubmitToDesktop(string id,string title,string anchor,string message,out string error);
        SubmitToDesktop desktopSubmit = DesktopComposer.TrySend;
        string recoveredDraft, recoveryNote;
        internal Companion(string directory, ThreadReader reader, SubmitToDesktop submit) : this(directory)
        { sharedReader = reader; desktopSubmit = submit; }
        List<SharedLine> shown = new List<SharedLine>();
        DateTime nextSync;
        bool sending, checkedQueue, hasSnapshot;
        string syncStatus = "正在连接原聊天…";
        public List<SharedLine> SharedHistory { get { return new List<SharedLine>(shown); } }
        public int SharedRevision { get; private set; }
        public string SharedSyncStatus { get { return syncStatus; } }
        public bool SharedBusy { get { return sending || !string.IsNullOrEmpty(State.QueuedText); } }
        public bool CanCancelQueued { get { return checkedQueue && !sending && !string.IsNullOrEmpty(State.QueuedMessage); } }

        internal static string NormalizeThreadId(string input)
        {
            input = (input ?? "").Trim();
            const string prefix = "codex://threads/";
            if (input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) input = input.Substring(prefix.Length).TrimEnd('/');
            Guid id;
            return Guid.TryParseExact(input, "D", out id) && id != Guid.Empty ? id.ToString("D") : null;
        }

        internal void BindSharedChat(string id)
        {
            id = NormalizeThreadId(id);
            if (id == null) throw new ArgumentException("请输入有效的 Codex 聊天 ID。");
            if (State.LinkedThread != id)
            {
                ClearPending(); shown = new List<SharedLine>(); hasSnapshot = false; SharedRevision++;
                recoveredDraft = recoveryNote = null;
                syncStatus = "正在连接原聊天…";
            }
            State.LinkedThread = id; State.Provider = "codex"; nextSync = DateTime.MinValue; Save();
        }

        public void OpenLinkedThread()
        {
            var id = NormalizeThreadId(State.LinkedThread);
            if (id == null) return;
            try { Process.Start(new ProcessStartInfo("codex://threads/" + id) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { syncStatus = "请先安装并打开 Codex 桌面端。"; }
        }

        ThreadReader Reader { get { return sharedReader ?? (sharedReader = new ThreadReader()); } }

        internal static string UserFacingText(string raw)
        {
            raw = (raw ?? "").Replace("\r\n","\n");
            int prefix = PetHeaderLength(raw);
            if (prefix == 0) return raw;
            int body = raw.IndexOf("\n\n",prefix,StringComparison.Ordinal);
            return body < 0 ? raw : raw.Substring(body + 2);
        }
        internal static string ComposePetMessage(string text, bool introduce, string context = "", string name = PetState.DefaultName, bool mature=false)
        {
            string manner=introduce ? DragonVoice.PersonaFor(mature) : mature ? DragonVoice.MatureManner : "当前是原来的Q版白龙少女，轻快亲切，"+ShortAddress;
            return PetPrefix + "你的名字是「"+name+"」。" + manner + context + "\n\n" + text;
        }

        static int PetHeaderLength(string text)
        {
            if (text.StartsWith(PetPrefix, StringComparison.Ordinal)) return PetPrefix.Length;
            if (text.StartsWith(LegacyPetPrefix, StringComparison.Ordinal)) return LegacyPetPrefix.Length;
            return 0;
        }

        internal static SharedLine FindDelivery(List<SharedLine> lines, string baselineId, string clientId, string text)
        {
            var exact = lines.FirstOrDefault(line => line.Role == "user" && !string.IsNullOrEmpty(clientId) && line.ClientId == clientId);
            if (exact != null) return exact;
            int baseline = lines.FindLastIndex(line => line.Id == baselineId);
            return lines.Skip(baseline + 1).FirstOrDefault(line => line.Role == "user" &&
                PetHeaderLength(line.Text.Replace("\r\n","\n")) > 0 && UserFacingText(line.Text) == text);
        }
        void ClearPending()
        {
            State.QueuedMessage = State.QueuedText = State.QueuedClient = State.LastUserBeforeSend = "";
            State.SentUtc = 0; checkedQueue = false;
        }

        async void PollSharedChat()
        {
            if (quitting || State.Provider != "codex" || DateTime.UtcNow < nextSync || !sharedGate.Wait(0)) return;
            string id = State.LinkedThread;
            try { await Synchronize(id); }
            catch (Exception e) { if (!quitting && id == State.LinkedThread) syncStatus = ConnectionError(e); }
            finally
            {
                nextSync = DateTime.UtcNow.AddSeconds(SharedBusy ? 3 : studio != null && studio.IsVisible ? 7 : 35);
                sharedGate.Release();
            }
        }

        static string ConnectionError(Exception e)
        {
            var rpc = e as ThreadReader.RpcError;
            if (rpc != null && rpc.Kind == "modelProviderNotConfigured") return "Codex 无法识别这条聊天的模型提供方。请在原聊天选择当前账户可用的模型提供方，然后重连。";
            if (rpc != null) return "Codex 请求失败：" + rpc.Message + "。可点「重连并检查」查看连接状态。";
            if (e is TimeoutException) return "读取聊天超时，稍后会自动重连。";
            if (e is System.IO.FileNotFoundException || e is System.ComponentModel.Win32Exception) return "请确认这台电脑已安装并打开 Codex。";
            return "暂时无法同步。请在 Codex 打开原聊天，确认账户和聊天 ID。";
        }

        public async Task<string> ReconnectSharedAsync()
        {
            await sharedGate.WaitAsync();
            string id = State.LinkedThread;
            try
            {
                if (State.Provider != "codex") return "已切换对话连接。";
                syncStatus = "正在重新连接并读取模型目录…";
                await Reader.ReconnectAsync();
                var snapshot = await Synchronize(id);
                int count = await Reader.ModelCountAsync(id,snapshot.Provider);
                if (id != State.LinkedThread || State.Provider != "codex") return "已切换对话连接。";
                if (count == 0) return "已连接原聊天，但此提供方返回了空模型目录。请在 Codex 核对账户与模型提供方后重连。";
                return "聊天已同步，模型目录中有 " + count + " 个可用模型。" +
                    (SharedBusy ? "正在核对上一条消息的回执。" : "可以发送草稿。");
            }
            catch (Exception error) { return ConnectionError(error); }
            finally { sharedGate.Release(); }
        }

        public string TakeRecoveredDraft()
        {
            string draft = recoveredDraft; recoveredDraft = null; return draft;
        }

        async Task<ThreadSnapshot> Synchronize(string id)
        {
            var snapshot = await Reader.ReadAsync(id);
            if (State.Provider != "codex" || id != State.LinkedThread || quitting) return snapshot;
            var lines = snapshot.Lines.Select(line => new SharedLine {
                Id = line.Id, Role = line.Role, TurnId = line.TurnId,
                Text = line.Role == "user" ? UserFacingText(line.Text) : line.Text
            }).ToList();
            string status = string.IsNullOrWhiteSpace(snapshot.Title) ? "已同步原聊天" : "已同步 · " + snapshot.Title;
            var oldAgent = shown.LastOrDefault(l => l.Role == "assistant");
            var latest = lines.LastOrDefault(l => l.Role == "assistant");
            if (!string.IsNullOrEmpty(State.QueuedText))
            {
                // Only accept a new pet-originated user item; identical earlier messages cannot settle this delivery.
                var delivered = FindDelivery(snapshot.Lines, State.LastUserBeforeSend, State.QueuedClient, State.QueuedText);
                if (delivered != null)
                {
                    checkedQueue = false;
                    bool answered = lines.Any(l => l.Role == "assistant" && l.TurnId == delivered.TurnId);
                    status = answered ? "已收到原聊天回复" : "已送达原聊天，正在等待回复…";
                    string failure;
                    if (answered) { ClearPending(); Save(); }
                    else if (snapshot.FailedTurns.TryGetValue(delivered.TurnId,out failure))
                    { recoveredDraft = State.QueuedText; recoveryNote = failure; ClearPending(); Save(); }
                    else if (AgeMinutes() > 12)
                    { recoveryNote = "上一条消息已送达，仍未读到最后回复。请在原聊天查看进度。"; ClearPending(); Save(); }
                }
                else
                {
                    if (!string.IsNullOrEmpty(State.QueuedClient))
                    {
                        string queueId = await Reader.FindQueuedAsync(id,State.QueuedMessage,State.QueuedClient);
                        if (State.Provider != "codex" || id != State.LinkedThread || quitting) return snapshot;
                        checkedQueue = !string.IsNullOrEmpty(queueId);
                        if (checkedQueue && State.QueuedMessage != queueId) { State.QueuedMessage = queueId; Save(); }
                    }
                    if (!checkedQueue && AgeMinutes() > 5)
                    {
                        ClearPending(); Save();
                        recoveryNote = "仍未确认上一条消息是否送达。请检查原聊天及其队列后再发送。";
                    }
                    else
                    {
                        lines.Add(new SharedLine { Id = "pending/" + State.QueuedClient, Role = "user", Text = State.QueuedText });
                        status = checkedQueue ? (AgeMinutes() < .5 ? "已在原聊天排队，可在开始前取消。" :
                            "原聊天仍未取走队列消息。可取回草稿，再从原聊天发送。") : "已提交，正在核对原聊天记录…";
                    }
                }
            }
            if (hasSnapshot && latest != null && (oldAgent == null || oldAgent.Id != latest.Id))
                ChatPose("我回好啦。双击我，接着看吧。", "happy");
            hasSnapshot = true;
            if (shown.Count != lines.Count || !shown.Zip(lines,(a,b) => a.Id == b.Id && a.Text == b.Text).All(same => same))
            { shown = lines; SharedRevision++; }
            syncStatus = recoveryNote ?? status;
            return snapshot;
        }

        double AgeMinutes()
        {
            return (DateTime.UtcNow.Ticks - State.SentUtc) / (double)TimeSpan.TicksPerMinute;
        }

        public Task<string> QueueSharedDraftAsync(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.Length > 6000 || State.Provider != "codex")
                return Task.FromResult("请在共享聊天里输入 1 到 6000 字。");
            return SendSharedAsync(text,true);
        }

        async Task<string> SendSharedAsync(string text, bool queueOnly = false)
        {
            if (SharedBusy) return "上一条消息正在处理。";
            PlayRequestedScene(text);
            sending = true;
            recoveryNote = null;
            string id = State.LinkedThread;
            bool mayBeSubmitted = false;
            await sharedGate.WaitAsync();
            try
            {
                if (State.Provider != "codex" || State.LinkedThread != id) return "连接已切换。";
                syncStatus = "正在核对原聊天…";
                var snapshot = await Synchronize(id);
                if (State.Provider != "codex" || State.LinkedThread != id) return "连接已切换。";
                var lastUser = snapshot.Lines.LastOrDefault(l => l.Role == "user");
                if (!queueOnly && (lastUser == null || string.IsNullOrWhiteSpace(snapshot.Title)))
                    return "还没有可供核对的聊天标题与消息，请先在原聊天里说一句话。";
                string anchor = string.Join("\n",snapshot.Lines.Where(l => l.Role == "user").Reverse().Take(3)
                    .SelectMany(l => UserFacingText(l.Text).Split('\n')).Where(s => s.Trim().Length >= 4).Take(12));
                string wire = ComposePetMessage(text,!snapshot.Lines.Any(l => l.Role == "user" && l.Text.StartsWith(PetPrefix,StringComparison.Ordinal)),CareContext(),PetName,State.MatureForm);
                string problem = "";
                string queue = "", client = Guid.NewGuid().ToString("D");
                // Journal the intent before either transport can accept it. On restart only reconcile receipts.
                State.LastUserBeforeSend = lastUser == null ? "" : lastUser.Id;
                State.QueuedClient = client; State.QueuedText = text;
                State.QueuedMessage = ""; State.SentUtc = DateTime.UtcNow.Ticks;
                Save();
                mayBeSubmitted = true;
                bool submitted = !queueOnly && await Task.Run(() => desktopSubmit(id,snapshot.Title,anchor,wire,out problem));
                if (!submitted)
                {
                    if (queueOnly || problem.StartsWith("正在回复：", StringComparison.Ordinal))
                    {
                        try { queue = await Reader.QueueAsync(id,wire,client); }
                        catch (ThreadReader.RpcError) { ClearPending(); Save(); mayBeSubmitted = false; throw; }
                    }
                    else if (!problem.StartsWith("待核对：", StringComparison.Ordinal))
                    { ClearPending(); Save(); return problem; }
                }
                State.QueuedMessage = queue;
                checkedQueue = queue.Length > 0;
                Save();
                var pending = new List<SharedLine>(shown);
                pending.Add(new SharedLine { Role = "user", Text = text, Id = "pending/" + client });
                shown = pending; SharedRevision++;
                syncStatus = checkedQueue ? "已在原聊天排队，可在开始前取消。" : "正在等待原聊天回复…";
                ChatPose("我看看前面聊到哪儿了。","think");
                return "";
            }
            catch (Exception e)
            {
                return mayBeSubmitted ? "送达状态待核对，正在使用这条消息的标识查询回执。可点「重连并检查」。" : ConnectionError(e);
            }
            finally { sending = false; nextSync = DateTime.MinValue; sharedGate.Release(); }
        }

        public async Task CancelQueuedAsync()
        {
            await sharedGate.WaitAsync();
            try
            {
                if (!CanCancelQueued) return;
                await Reader.DeleteQueuedAsync(State.LinkedThread,State.QueuedMessage);
                recoveredDraft = State.QueuedText;
                ClearPending(); Save(); await Synchronize(State.LinkedThread);
                recoveryNote = syncStatus = "已取消排队，原文可继续编辑。";
            }
            catch (Exception) { syncStatus = "队列可能已经开始处理，请打开原聊天核对。"; }
            finally { sharedGate.Release(); }
        }
    }
}
