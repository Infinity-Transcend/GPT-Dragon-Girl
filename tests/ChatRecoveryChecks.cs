using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace Lunaria
{
    internal static class ChatRecoveryChecks
    {
        internal const string Marker = "GPT_DRAGON_GIRL_CHECKS_FIXTURE";
        const string Prompt = "今天去看星星吗？";

        // The test executable speaks the same stdio protocol as the public CLI.
        // Only this process's synthetic fixture can enable the server.
        public static int RunFakeServer()
        {
            string folder = Environment.GetEnvironmentVariable(Marker);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 2;
            // App-server speaks UTF-8 over pipes. A detached Windows runner has
            // valid pipe handles but no console on which to set a code page.
            var utf8=new UTF8Encoding(false,true);
            using(var input=new StreamReader(Console.OpenStandardInput(),utf8,true))
            using(var output=new StreamWriter(Console.OpenStandardOutput(),utf8){AutoFlush=true})
                return Serve(folder,input,output);
        }

        static int Serve(string folder,TextReader input,TextWriter output)
        {
            var json = new JavaScriptSerializer();
            string raw;
            while ((raw = input.ReadLine()) != null)
            {
                var request = (Dictionary<string,object>)json.DeserializeObject(raw);
                string method = (string)request["method"];
                if (method == "initialized") continue;
                File.AppendAllText(Path.Combine(folder,"methods"),method+"\n");
                var parameters = (Dictionary<string,object>)request["params"];
                object result;
                switch (method)
                {
                    case "initialize": result = new {}; break;
                    case "thread/read":
                        if((bool)parameters["includeTurns"])return 6;
                        result = new { thread = new { id=parameters["threadId"], name = "Fixture", modelProvider = "fixture", status = new { type = "notLoaded" } } }; break;
                    case "thread/turns/list":
                        var turns = new List<object>();
                        string delivery = Path.Combine(folder,"delivery");
                        if (File.Exists(delivery))
                        {
                            var items = new List<object> { User("delivered",File.ReadAllText(delivery)) };
                            bool failure = File.Exists(Path.Combine(folder,"error"));
                            if (!failure) items.Add(new { id = "reply", type = "agentMessage", phase = "final_answer", text = "好呀。" });
                            turns.Add(new { id = "turn2", status = failure ? "failed" : "completed", items = items });
                        }
                        turns.Add(new { id = "turn1", status = "completed", items = new[] { User("prior","上次的聊天。") } });
                        result = new { data = turns }; break;
                    case "model/list":
                        if (parameters.ContainsKey("modelProvider") && (string)parameters["modelProvider"] != "fixture") return 3;
                        if (File.Exists(Path.Combine(folder,"bad-models")))
                        {
                            output.WriteLine(json.Serialize(new { id = request["id"], error = new {
                                code = -32600, data = new { type = "modelProviderNotConfigured" }
                            } }));
                            continue;
                        }
                        result = new { data = new[] { new { id = "model1" }, new { id = "model2" } } }; break;
                    case "thread/queue/list":
                        string queued = Path.Combine(folder,"queued-client");
                        result = new { data = File.Exists(queued) ?
                            new object[] { new { id = "q1", clientUserMessageId = File.ReadAllText(queued) } } : new object[0] };
                        break;
                    case "thread/queue/add":
                        File.WriteAllText(Path.Combine(folder,"queued-client"),(string)parameters["clientUserMessageId"]);
                        result = new { queuedSubmission = new { id = "q1" } }; break;
                    case "thread/queue/delete":
                        if ((string)parameters["queuedSubmissionId"] != "q1") return 5;
                        File.Delete(Path.Combine(folder,"queued-client"));
                        result = new {}; break;
                    default: return 4;
                }
                output.WriteLine(json.Serialize(new { id = request["id"], result = result }));
            }
            return 0;
        }

        static object User(string id,string text)
        {
            return new { id = id, type = "userMessage", content = new[] { new { type = "text", text = text } } };
        }

        internal static void Run(string profile,Action<bool,string> expect)
        {
            string folder = Path.Combine(profile,"chat-recovery");
            Directory.CreateDirectory(folder);
            string previous = Environment.GetEnvironmentVariable(Marker);
            Environment.SetEnvironmentVariable(Marker, folder);
            try
            {
                using (var reader = new ThreadReader(() => Assembly.GetExecutingAssembly().Location))
                {
                    int attempts = 0;
                    var app = new Companion(folder,reader,delegate(string id,string title,string anchor,string wire,out string issue) {
                        attempts++;
                        issue = attempts == 1 ? "模型目录尚未就绪，草稿已保留。" : "";
                        if (attempts == 1) return false;
                        File.WriteAllText(Path.Combine(folder,"delivery"),wire);
                        return true;
                    });
                    app.BindSharedChat(Guid.NewGuid().ToString("D"));
                    string first = app.ReplyAsync(Prompt).GetAwaiter().GetResult();
                    expect(!app.SharedBusy && first.Contains("草稿") && app.State.QueuedText == "", "Unsubmitted model failure unlocks composer for retry");
                    string badModels = Path.Combine(folder,"bad-models");
                    File.WriteAllText(badModels,"");
                    expect(app.ReconnectSharedAsync().GetAwaiter().GetResult().Contains("模型提供方"), "Model error -32600 produces provider-specific recovery status");
                    File.Delete(badModels);
                    expect(app.ReconnectSharedAsync().GetAwaiter().GetResult().Contains("2 个可用模型") && attempts == 1,
                        "Reconnect refreshes actual bound-provider catalog without resending a draft");
                    expect(app.ReplyAsync(Prompt).GetAwaiter().GetResult() == "" && app.SharedBusy, "Manual retry records one accepted submission");
                    app.ReconnectSharedAsync().GetAwaiter().GetResult();
                    expect(!app.SharedBusy && attempts == 2 && app.SharedHistory.Count(line => line.Text == Prompt) == 1 &&
                        app.SharedHistory.Any(line => line.Text == "好呀。"), "Retry recovers a single same-thread message and its reply");
                    File.Delete(Path.Combine(folder,"delivery"));
                    File.WriteAllText(Path.Combine(folder,"error"),"");
                    app.ReplyAsync(Prompt).GetAwaiter().GetResult();
                    app.ReconnectSharedAsync().GetAwaiter().GetResult();
                    expect(!app.SharedBusy && app.TakeRecoveredDraft() == Prompt, "Explicit failed turn releases the waiting state and restores the original text");
                    int previousAttempts = attempts;
                    app.QueueSharedDraftAsync("保留在队列里").GetAwaiter().GetResult();
                    expect(app.CanCancelQueued && attempts == previousAttempts, "Queue fallback works without the desktop model picker or touching its draft");
                    app.CancelQueuedAsync().GetAwaiter().GetResult();
                    expect(!app.SharedBusy && app.TakeRecoveredDraft() == "保留在队列里", "Unconsumed queued text can be safely recovered into the editor");
                    File.Delete(Path.Combine(folder,"error"));
                    File.Delete(Path.Combine(folder,"delivery"));
                    app.ReconnectSharedAsync().GetAwaiter().GetResult();
                    const string sceneText = "龙娘，请给我撒个娇吧！";
                    app.ReplyAsync(sceneText).GetAwaiter().GetResult();
                    expect(app.CurrentScene != null && app.CurrentScene.Key=="sleeve" &&
                        Companion.UserFacingText(File.ReadAllText(Path.Combine(folder,"delivery")))==sceneText,
                        "Shared chat send plays the requested scene and delivers the original words to the fixture thread");
                    app.ReconnectSharedAsync().GetAwaiter().GetResult();
                    expect(!app.SharedBusy && app.SceneRunning && app.SharedHistory.Any(line=>line.Text==sceneText),
                        "The fixture reply is synchronized while the requested scene continues");
                    app.InterruptScene();
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(Marker,previous);
                foreach (string name in new[] { "delivery", "error", "bad-models", "methods", "queued-client", "companion.xml", "companion.xml.bak", "companion.xml.tmp" })
                    File.Delete(Path.Combine(folder,name));
                Directory.Delete(folder);
            }
        }
    }
}
