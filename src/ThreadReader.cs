using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Lunaria
{
    public sealed class SharedLine
    {
        public string Id, TurnId, ClientId, Role, Phase, Text;
    }

    public sealed class ThreadSnapshot
    {
        public string Title, Provider;
        public readonly Dictionary<string,string> FailedTurns = new Dictionary<string,string>();
        public bool Active;
        public List<SharedLine> Lines = new List<SharedLine>();
    }

    // Reading persisted history and managing queued submissions do not resume or steer a turn.
    internal sealed class ThreadReader : IDisposable
    {
        readonly SemaphoreSlim serial = new SemaphoreSlim(1, 1);
        readonly object lifetime = new object();
        readonly Func<string> locateCodex;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };
        Process process;
        StreamWriter writer;
        bool disposed;
        int nextId;

        public ThreadReader() : this(FindCodex) { }
        internal ThreadReader(Func<string> locateCodex) { this.locateCodex = locateCodex; }

        // Capability detection is independent of the user's conversations and credentials.
        internal Task<int> ProbeAsync()
        {
            return RunSerializedAsync(true,(peer,watch) => {
                var result=Request(peer,watch,"model/list",new { limit=100, includeHidden=false });
                return Objects(result,"data").Count(model=>Field(model,"id").Length!=0);
            });
        }

        internal Task<string> PreviewTitleAsync(string id)
        {
            return RunAsync(id,true,(peer,watch) => {
                var metadata=Request(peer,watch,"thread/read",new { threadId=id, includeTurns=false });
                var thread=ObjectAt(metadata,"thread");
                if(thread==null || !string.Equals(Field(thread,"id"),id,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Codex 未确认这段聊天的 ID。");
                string title=Field(thread,"name").Trim();
                return title.Length==0 ? "未命名的 Codex 聊天" : title;
            });
        }

        public Task<ThreadSnapshot> ReadAsync(string threadId)
        {
            return RunAsync(threadId, true, (peer, watch) =>
            {
                var metadata = Request(peer, watch, "thread/read", new { threadId = threadId, includeTurns = false });
                // Summary preserves user and final assistant messages without large tool transcripts.
                var history = Request(peer, watch, "thread/turns/list", new {
                    threadId = threadId, limit = 8, sortDirection = "desc", itemsView = "summary"
                });
                return Decode(metadata, history);
            });
        }

        public Task<string> QueueAsync(string threadId, string wireText, string clientId)
        {
            if (string.IsNullOrWhiteSpace(wireText) || string.IsNullOrWhiteSpace(clientId)) throw new ArgumentException("队列消息或标识为空。");
            // A disconnect may happen after the server has saved the submission. Never resend a write automatically.
            return RunAsync(threadId, false, (peer, watch) =>
            {
                var result = Request(peer, watch, "thread/queue/add", new {
                    threadId = threadId, clientUserMessageId = clientId,
                    input = new[] { new { type = "text", text = wireText, text_elements = new object[0] } }
                });
                string queueId = Field(ObjectAt(result,"queuedSubmission"), "id");
                if (queueId == "") throw new InvalidDataException("Codex 未返回队列消息标识。");
                return queueId;
            });
        }

        public async Task<bool> QueueContainsAsync(string threadId, string queueId)
        {
            return !string.IsNullOrEmpty(await FindQueuedAsync(threadId,queueId,null).ConfigureAwait(false));
        }

        public Task<string> FindQueuedAsync(string threadId, string queueId, string clientId)
        {
            return RunAsync(threadId, true, (peer, watch) =>
            {
                string cursor = null;
                var visited = new HashSet<string>();
                do
                {
                    var result = Request(peer, watch, "thread/queue/list", new { threadId = threadId, cursor = cursor, limit = 50 });
                    var match = Objects(result,"data").FirstOrDefault(item =>
                        (!string.IsNullOrEmpty(queueId) && Field(item,"id") == queueId) ||
                        (!string.IsNullOrEmpty(clientId) && Field(item,"clientUserMessageId") == clientId));
                    if (match != null) return Field(match,"id");
                    cursor = Field(result, "nextCursor");
                } while (cursor != "" && visited.Add(cursor));
                return "";
            });
        }

        public async Task ReconnectAsync()
        {
            await serial.WaitAsync().ConfigureAwait(false);
            try { await Task.Run(() => { lock (lifetime) { Stop(); } }).ConfigureAwait(false); }
            finally { serial.Release(); }
        }

        public Task<int> ModelCountAsync(string threadId, string provider)
        {
            return RunAsync(threadId,true,(peer,watch) => {
                var parameters = new Dictionary<string,object> { { "limit", 100 }, { "includeHidden", false } };
                if (!string.IsNullOrWhiteSpace(provider)) parameters.Add("modelProvider",provider);
                var catalog = Request(peer,watch,"model/list",parameters);
                return Objects(catalog,"data").Count(item => !string.IsNullOrEmpty(Field(item,"id")));
            });
        }

        internal Task DeleteQueuedAsync(string threadId, string queueId)
        {
            return RunAsync(threadId, false, (peer, watch) => Request(peer, watch, "thread/queue/delete", new {
                threadId = threadId, queuedSubmissionId = queueId
            }));
        }

        Task<T> RunAsync<T>(string threadId, bool mayRetry, Func<Process,Stopwatch,T> operation)
        {
            Guid validId;
            if (!Guid.TryParse(threadId, out validId)) throw new ArgumentException("聊天标识无效。", "threadId");
            return RunSerializedAsync(mayRetry,operation);
        }

        async Task<T> RunSerializedAsync<T>(bool mayRetry, Func<Process,Stopwatch,T> operation)
        {
            await serial.WaitAsync().ConfigureAwait(false);
            try
            {
                return await Task.Run(() => WithReconnect(mayRetry, operation)).ConfigureAwait(false);
            }
            finally { serial.Release(); }
        }

        T WithReconnect<T>(bool mayRetry, Func<Process,Stopwatch,T> operation)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    var watch = Stopwatch.StartNew();
                    var peer = Connect(watch);
                    return operation(peer, watch);
                }
                catch (Exception ex)
                {
                    if (!(ex is IOException) && !(ex is TimeoutException) && !(ex is InvalidOperationException)) throw;
                    lock (lifetime)
                    {
                        Stop();
                        if (disposed) throw new ObjectDisposedException("ThreadReader");
                    }
                    if (!mayRetry || attempt != 0 || ex is RpcError) throw;
                }
            }
        }

        Process Connect(Stopwatch watch)
        {
            Process peer;
            lock (lifetime)
            {
                if (disposed) throw new ObjectDisposedException("ThreadReader");
                if (process != null && !process.HasExited) return process;
                Stop();
                var config = new ProcessStartInfo {
                    FileName = locateCodex(), Arguments = "app-server --listen stdio://",
                    UseShellExecute = false, CreateNoWindow = true,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false)
                };
                // Inherit the interactive user's normal profile. Never append chat text to a command line.
                peer = Process.Start(config);
                process = peer;
                peer.BeginErrorReadLine();
                writer = new StreamWriter(peer.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
            }
            Request(peer, watch, "initialize", new {
                clientInfo = new { name = "lunaria_reader", title = "GPT龙娘", version = typeof(ThreadReader).Assembly.GetName().Version.ToString(3) }, capabilities = new { experimentalApi = true }
            });
            Write(peer, new { method = "initialized" });
            return peer;
        }

        void Write(Process peer, object value)
        {
            StreamWriter input;
            lock (lifetime)
            {
                if (disposed) throw new ObjectDisposedException("ThreadReader");
                if (peer != process) throw new IOException("Codex 历史连接已关闭。");
                input = writer;
            }
            var write = input.WriteLineAsync(json.Serialize(value));
            if (Task.WhenAny(write, Task.Delay(4000)).GetAwaiter().GetResult() != write)
                throw new TimeoutException("连接 Codex 写入超时。");
            write.GetAwaiter().GetResult();
        }

        internal sealed class RpcError : IOException
        {
            public readonly string Kind;
            public RpcError(string method, object code, string kind) : base(method + "（" + code + "）") { Kind = kind; }
        }

        Dictionary<string,object> Request(Process peer, Stopwatch watch, string method, object args)
        {
            int id = ++nextId;
            Write(peer, new { method = method, id = id, @params = args });
            while (true)
            {
                int remaining = Math.Max(0, 12000 - (int)watch.ElapsedMilliseconds);
                Task<string> read = peer.StandardOutput.ReadLineAsync();
                if (Task.WhenAny(read, Task.Delay(remaining)).GetAwaiter().GetResult() != read)
                    throw new TimeoutException("读取 Codex 聊天记录超时。");
                string line = read.GetAwaiter().GetResult();
                if (line == null) throw new EndOfStreamException("Codex 历史连接已结束。");
                var packet = json.DeserializeObject(line) as Dictionary<string,object>;
                if (Value(packet, "method") != null) continue;
                object responseId = Value(packet, "id");
                if (!(responseId is int) || (int)responseId != id) continue;
                var error = ObjectAt(packet, "error");
                if (error != null) throw new RpcError(method, Value(error,"code"), Field(ObjectAt(error,"data"),"type"));
                var result = ObjectAt(packet, "result");
                if (result == null) throw new InvalidDataException("Codex 历史接口返回了未知格式。");
                return result;
            }
        }

        internal static ThreadSnapshot Decode(Dictionary<string,object> metadata, Dictionary<string,object> history)
        {
            var thread = ObjectAt(metadata, "thread");
            var snapshot = new ThreadSnapshot { Title = Field(thread, "name"), Provider = Field(thread,"modelProvider"),
                Active = Field(ObjectAt(thread, "status"), "type") == "active" };
            if (string.IsNullOrWhiteSpace(snapshot.Title)) snapshot.Title = "当前 Codex 聊天";
            var turns = Objects(history, "data").ToArray();
            if (turns.Length > 0 && Field(turns[0], "status") == "inProgress") snapshot.Active = true;
            foreach (var turn in turns.Reverse())
            {
                var turnId = Field(turn, "id");
                var turnError = ObjectAt(turn,"error");
                // Separate app servers can report a live turn as interrupted. Only act on explicit terminal evidence.
                if (Field(turn,"status") == "failed" || (Field(turn,"status") == "interrupted" && turnError != null))
                    snapshot.FailedTurns[turnId] = "原聊天这一轮已中止。可以重连后重新发送。";
                var items = Objects(turn, "items").ToArray();
                // Legacy models may omit phase. Only a completed turn's final assistant item qualifies.
                var lastAssistant = items.LastOrDefault(i => Field(i, "type") == "agentMessage");
                foreach (var item in items)
                {
                    string type = Field(item, "type");
                    string phase = Field(item, "phase");
                    string text;
                    if (type == "userMessage")
                    {
                        text = CleanUserText(string.Join("\n", Objects(item, "content")
                            .Where(i => Field(i, "type") == "text").Select(i => Field(i, "text"))));
                    }
                    else if (type == "agentMessage" && Visible(item) &&
                        (phase == "final_answer" || (phase == "" && item == lastAssistant && Field(turn,"status") == "completed")))
                    {
                        text = Field(item, "text").Trim();
                    }
                    else continue;
                    if (text.Length == 0) continue;
                    snapshot.Lines.Add(new SharedLine {
                        Id = Field(item, "id"), ClientId = Field(item, "clientId"), TurnId = turnId, Phase = phase,
                        Role = type == "userMessage" ? "user" : "assistant", Text = text
                    });
                }
            }
            return snapshot;
        }

        static bool Visible(Dictionary<string,object> item)
        {
            var moderation = ObjectAt(item, "moderation");
            if (moderation == null) return true;
            var mode = Field(ObjectAt(moderation, "display"), "mode");
            return mode == "show" || (mode == "" && !object.Equals(Value(moderation,"moderated"), true));
        }

        static string CleanUserText(string text)
        {
            text = text.Trim();
            if (text.StartsWith("<environment_context>", StringComparison.Ordinal))
            {
                const string endTag = "</environment_context>";
                int end = text.IndexOf(endTag, StringComparison.Ordinal);
                if (end >= 0) text = text.Substring(end + endTag.Length).Trim();
            }
            if (Regex.IsMatch(text, @"^#{1,2} Files mentioned by the user:", RegexOptions.IgnoreCase))
            {
                var boundary = Regex.Match(text, @"(?im)^#{1,2} My request(?: for Codex)?:[ \t]*\r?$");
                if (boundary.Success) text = text.Substring(boundary.Index + boundary.Length).Trim();
            }
            return text;
        }

        static object Value(Dictionary<string,object> d, string key) { object value; return d != null && d.TryGetValue(key, out value) ? value : null; }
        static string Field(Dictionary<string,object> d, string key) { return Value(d,key) as string ?? ""; }
        static Dictionary<string,object> ObjectAt(Dictionary<string,object> d, string key) { return Value(d,key) as Dictionary<string,object>; }
        static IEnumerable<Dictionary<string,object>> Objects(Dictionary<string,object> d, string key)
        { return (Value(d,key) as object[] ?? new object[0]).OfType<Dictionary<string,object>>(); }

        internal static string FindCodex()
        {
            var packaged = PackagePaths().OrderByDescending(p => p.Key).Select(p => p.Value).FirstOrDefault();
            if (packaged != null) return packaged;
            string cwd = Path.GetFullPath(Environment.CurrentDirectory).TrimEnd('\\');
            foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                string dir = entry.Trim().Trim('"').TrimEnd('\\');
                if (!Regex.IsMatch(dir, @"^[A-Za-z]:[\\/]")) continue;
                try
                {
                    dir = Path.GetFullPath(dir);
                    if (string.Equals(dir, cwd, StringComparison.OrdinalIgnoreCase)) continue;
                    string candidate = Path.Combine(dir, "codex.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException) { }
                catch (NotSupportedException) { }
                catch (PathTooLongException) { }
            }
            throw new FileNotFoundException("找不到 Codex 程序。请先安装并打开 Codex 桌面版。");
        }

        static List<KeyValuePair<Version,string>> PackagePaths()
        {
            const string family = "OpenAI.Codex_2p2nqsd0c76g0";
            var paths = new List<KeyValuePair<Version,string>>();
            uint count = 0, length = 0;
            if (GetPackagesByPackageFamily(family, ref count, null, ref length, IntPtr.Zero) != 122 || count == 0)
                return paths;
            var names = new IntPtr[count];
            IntPtr buffer = Marshal.AllocHGlobal(checked((int)length * 2));
            try
            {
                if (GetPackagesByPackageFamily(family, ref count, names, ref length, buffer) != 0) return paths;
                for (int i = 0; i < count; i++)
                {
                    string name = Marshal.PtrToStringUni(names[i]);
                    uint pathLength = 0;
                    if (GetPackagePathByFullName(name, ref pathLength, null) != 122) continue;
                    var path = new StringBuilder((int)pathLength);
                    if (GetPackagePathByFullName(name, ref pathLength, path) != 0) continue;
                    Version version;
                    string[] parts = name.Split('_');
                    string candidate = Path.Combine(path.ToString(), "app", "resources", "codex.exe");
                    if (parts.Length > 1 && Version.TryParse(parts[1], out version) && File.Exists(candidate))
                        paths.Add(new KeyValuePair<Version,string>(version, candidate));
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
            return paths;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetPackagesByPackageFamily(string family, ref uint count, [Out] IntPtr[] names, ref uint length, IntPtr buffer);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder path);

        void Stop()
        {
            if (process == null) return;
            try
            {
                try { process.StandardInput.Close(); } catch (IOException) { }
                if (!process.WaitForExit(250)) process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            finally { process.Dispose(); process = null; writer = null; }
        }

        public void Dispose()
        {
            lock (lifetime) { disposed = true; Stop(); }
        }
    }
}
