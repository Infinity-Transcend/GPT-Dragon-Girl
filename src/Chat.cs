using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Lunaria
{
    public sealed partial class Companion
    {
        string Persona { get { return "你的名字是「"+PetName+"」。" + DragonVoice.PersonaFor(State.MatureForm) + " 此连接只接收聊天文字并生成答复。"; } }
        readonly List<Dictionary<string,string>> history = new List<Dictionary<string,string>>();
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        static readonly HttpClient cloud = Client(true);
        static readonly HttpClient local = Client(false);
        string sessionKey = "";
        int chatGeneration;

        static HttpClient Client(bool proxy)
        {
            return new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = proxy }) { Timeout = TimeSpan.FromSeconds(90), MaxResponseContentBufferSize = 2000000 };
        }
        internal const string InstantLabel="ChatGPT 桌面端 · 即时", WebChatLabel="共享 ChatGPT 聊天（网页）";
        public string ChatModeLabel { get { return State.Provider == "instant" ? InstantLabel : State.Provider == "chatgpt" ? WebChatLabel : State.Provider == "codex" ? "共享 Codex 聊天" : State.Provider == "openai" ? "OpenAI" : State.Provider == "ollama" ? "Ollama" : "本地对话"; } }
        static Dictionary<string,string> Line(string role, string value)
        { return new Dictionary<string,string> { { "role", role }, { "content", value } }; }

        public Task<string> ReplyAsync(string text)
        {
            return ReplyAsync(text, State.Provider == "openai" ? cloud : local);
        }

        internal async Task<string> ReplyAsync(string text, HttpClient transport)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return "我在听。";
            if (text.Length > 6000) return "一条消息最多 6000 字，可以分几次告诉我。";
            if (UsesChatGpt) return await SendChatGptAsync(text);
            if (State.Provider == "codex") return await SendSharedAsync(text);
            if (IsWeatherQuestion(text)) {
                await RefreshWeather(false);
                return TellWeather();
            }
            if (State.Provider == "local") return Reply(text);
            PlayRequestedScene(text);
            string command = Command(text);
            if (command != null) return command;
            bool online = State.Provider == "openai";
            int generation = chatGeneration;
            var messages = history.Select(h => new Dictionary<string,string>(h)).ToList();
            messages.Add(Line("user",text));
            string key = sessionKey;
            if (online && string.IsNullOrWhiteSpace(key)) key = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
            if (online && string.IsNullOrWhiteSpace(key)) return "请在「桌宠设置 → 对话连接 → 配置连接」输入本次使用的 OpenAI API 密钥，或设置 OPENAI_API_KEY 后重启桌宠。";
            object payload;
            string persona = Persona + CareContext();
            if (online) payload = new { model = State.OpenAIModel, instructions = persona, input = messages, store = false, max_output_tokens = 1200 };
            else
            {
                messages.Insert(0,Line("system",persona));
                payload = new { model = State.OllamaModel, messages = messages, stream = false };
            }
            string url = online ? "https://api.openai.com/v1/responses" : "http://127.0.0.1:11434/api/chat";
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    if (online) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",key.Trim());
                    request.Content = new StringContent(json.Serialize(payload),Encoding.UTF8,"application/json");
                    using (var response = await transport.SendAsync(request))
                    {
                        if (generation != chatGeneration) return "连接已切换，请重新发送这条消息。";
                        if (!response.IsSuccessStatusCode)
                        {
                            if ((int)response.StatusCode == 401) return "服务拒绝了密钥，请检查 AI 连接设置。";
                            if ((int)response.StatusCode == 429) return "服务额度或请求频率已达上限，请检查账户或稍后再试。";
                            if ((int)response.StatusCode == 404 || (int)response.StatusCode == 400) return "请检查模型名称及可用权限。Ollama 需要已经下载对应模型。";
                            return "服务返回 HTTP " + (int)response.StatusCode + "，请稍后重试。";
                        }
                        string reply = ParseMessage(await response.Content.ReadAsStringAsync(),online);
                        if (string.IsNullOrWhiteSpace(reply)) return "服务没有返回文字，请尝试换个问法。";
                        if (generation != chatGeneration) return "连接已切换，请重新发送这条消息。";
                        history.Add(Line("user",text)); history.Add(Line("assistant",reply));
                        if (history.Count > 12) history.RemoveRange(0,2);
                        ChatPose("我把回复写在手帐里了。","happy");
                        return reply;
                    }
                }
            }
            catch (TaskCanceledException) { return "等待回复超时了。你可以重新发送。"; }
            catch (HttpRequestException) { return online ? "连不上 OpenAI，请检查网络连接。" : "连不上本机 Ollama。请确认服务正在运行，并已下载设置中的模型。"; }
            catch (ArgumentException) { return "服务返回了无法读取的数据，请检查模型和连接设置。"; }
            catch (InvalidOperationException) { return "无法读取这次回复，请检查模型设置。"; }
            catch (FormatException) { return "密钥格式有误，请重新填写。"; }
        }
        internal string ParseMessage(string raw, bool online)
        {
            var body = json.DeserializeObject(raw) as Dictionary<string,object>;
            if (body == null) return "";
            if (!online) return Field(ObjectAt(body,"message"),"content");
            var lines = new List<string>();
            foreach (var part in ArrayAt(body,"output"))
                foreach (var block in ArrayAt(part as Dictionary<string,object>,"content"))
                {
                    var dict = block as Dictionary<string,object>;
                    string value = Field(dict,"text");
                    if (string.IsNullOrWhiteSpace(value)) value = Field(dict,"refusal");
                    if (!string.IsNullOrWhiteSpace(value)) lines.Add(value);
                }
            return string.Join("\n",lines);
        }
        static object Value(Dictionary<string,object> d, string k) { object v; return d != null && d.TryGetValue(k,out v) ? v : null; }
        static Dictionary<string,object> ObjectAt(Dictionary<string,object> d, string k) { return Value(d,k) as Dictionary<string,object>; }
        static object[] ArrayAt(Dictionary<string,object> d,string k) { return Value(d,k) as object[] ?? new object[0]; }
        static string Field(Dictionary<string,object> d,string k) { return Value(d,k) as string ?? ""; }

        private Window chatSettings;
        public void OpenChatSettings()
        {
            if (chatSettings!=null) { chatSettings.Activate(); return; }
            // Keep the account's separate browser usable while choosing a conversation.
            chatSettings=ChatSettingsWindow();
            chatSettings.Closed+=delegate {chatSettings=null;};
            chatSettings.Show();
        }

        internal Window ChatSettingsWindow()
        {
            var dialog = new Window { Title = "AI 连接 · "+PetName, SizeToContent = SizeToContent.Height, Width = 440, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Owner = studio, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brushes.WhiteSmoke, FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = 14 };
            var root = new StackPanel { Margin = new Thickness(26) }; dialog.Content = root;
            root.Children.Add(new TextBlock { Text = "对话连接", FontSize = 26, FontWeight = FontWeights.SemiBold, Foreground = Brushes.DarkSlateBlue });
            root.Children.Add(new TextBlock { Text = "选择桌宠回答消息的方式", Margin = new Thickness(0,4,0,14) });
            var provider = new ComboBox { Padding = new Thickness(8), ItemsSource = new[] { "离线陪伴", "OpenAI API", "本机 Ollama", "共享已有 Codex 聊天", WebChatLabel, InstantLabel },
                SelectedIndex = State.Provider == "instant" ? 5 : State.Provider == "chatgpt" ? 4 : State.Provider == "codex" ? 3 : State.Provider == "openai" ? 1 : State.Provider == "ollama" ? 2 : 0 };
            System.Windows.Automation.AutomationProperties.SetName(provider,"对话连接方式");
            root.Children.Add(provider);
            var modelLabel = new TextBlock { Text = "模型名称", Margin = new Thickness(0,16,0,4) };
            var model = new TextBox { Padding = new Thickness(8) };
            var keyLabel = new TextBlock { Text = "本次会话的 API 密钥", Margin = new Thickness(0,12,0,4) };
            var secret = new PasswordBox { Padding = new Thickness(8), Password = sessionKey, MaxLength = 500 };
            var info = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray, Margin = new Thickness(0,14,0,20), LineHeight = 22 };
            var codexPicker = new CodexConnectionPicker(Reader,model,info);
            var pickRow=new WrapPanel{Margin=new Thickness(0,8,0,0)};
            var pick=new Button{Content="选择网页聊天",Padding=new Thickness(9,5,9,5)};
            var useCurrent=new Button{Content="使用当前网页聊天",Padding=new Thickness(9,5,9,5),Margin=new Thickness(6,0,0,0)};
            pickRow.Children.Add(pick); pickRow.Children.Add(useCurrent);
            var instantRow=new WrapPanel{Margin=new Thickness(0,10,0,0)};
            var desktop=new Button{Content="打开 ChatGPT",Padding=new Thickness(8,5,8,5)};
            var pair=new Button{Content="在空白聊天中配对",Padding=new Thickness(8,5,8,5),Margin=new Thickness(5,0,0,0)};
            var copy=new Button{Content="复制配对词",Padding=new Thickness(8,5,8,5),Margin=new Thickness(5,0,0,0)};
            foreach(var button in new[]{desktop,pair,copy})instantRow.Children.Add(button);
            var save = new Button { Content = "保存连接", Background = Brushes.DarkSlateBlue, Foreground = Brushes.White, Padding = new Thickness(12,9,12,9), BorderThickness = new Thickness(0), IsDefault = true };
            string pairingCode=State.InstantPairingCode;
            if(!NativeInstantChatBridge.IsPairingCode(pairingCode))pairingCode=NativeInstantChatBridge.NewPairingCode();
            string instantHelp="在 ChatGPT 桌面端的「聊天」中新建一段空白对话，选择「即时」，然后点「在空白聊天中配对」。已有专属聊天可复制配对词并在其中发送。配好后点「保存连接」。";
            desktop.Click+=delegate { info.Text=NativeInstantChatBridge.Open(); };
            copy.Click+=delegate {
                try{RememberInstantPair(pairingCode);Clipboard.SetText(NativeInstantChatBridge.PairingPrompt(pairingCode,State.InstantPairingName,State.MatureForm));Save();
                    info.Text="已复制。请在桌宠专属的普通即时聊天中粘贴并发送，再回来保存连接。";}
                catch(System.Runtime.InteropServices.ExternalException){info.Text="剪贴板正在使用，请稍后再试。";}
            };
            bool pairing=false;
            dialog.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(pairing)e.Cancel=true;};
            pair.Click+=async delegate {
                if(pairing || ChatGptBusy || SharedBusy){info.Text="请等当前消息处理完再配对。";return;}
                pairing=true;provider.IsEnabled=instantRow.IsEnabled=save.IsEnabled=false;
                try{
                    RememberInstantPair(pairingCode);Save();
                    if(storeError){info.Text="暂时无法保存配对标记，请稍后重试。";return;}
                    info.Text="正在检查普通聊天、即时模式和空白输入框…";
                    string nameAtPairing=State.InstantPairingName;
                    bool matureAtPairing=State.MatureForm;
                    var result=await Task.Run(()=>NativeInstantChatBridge.PairNew(pairingCode,"你好，打个招呼吧",nameAtPairing,matureAtPairing));
                    info.Text=result.Status+(result.Confirmed ? " 回到这里点「保存连接」即可在小屋继续聊。" : "");
                }catch(Exception){info.Text="配对尚未确认。请核对原聊天，也可以复制配对词手动配对。";}
                finally{pairing=false;provider.IsEnabled=instantRow.IsEnabled=save.IsEnabled=true;}
            };
            pick.Click+=delegate { OpenChatGptPicker(); };
            useCurrent.Click+=delegate {
                string current=CurrentChatGptConversation;
                if(string.IsNullOrEmpty(current)) {
                    info.Text="请在桌宠的网页窗口打开一段自己的聊天，再点「使用当前网页聊天」。也可以直接粘贴聊天地址。"; return;
                }
                model.Text=current;
                info.Text="已填入所选聊天。点「保存连接」后，手帐会连接到这个地址。";
            };
            foreach (UIElement control in new UIElement[] { modelLabel,model,codexPicker,pickRow,instantRow,keyLabel,secret,info }) root.Children.Add(control);
            Action change = () =>
            {
                bool openai = provider.SelectedIndex == 1;
                bool web = provider.SelectedIndex == 4;
                model.MaxLength = web ? 2048 : 150;
                model.Text = web ? State.ChatGptUrl : provider.SelectedIndex == 3 ? State.LinkedThread : openai ? State.OpenAIModel : State.OllamaModel;
                modelLabel.Text = web ? "陪伴专用的 ChatGPT 聊天链接" : provider.SelectedIndex == 3 ? "聊天 ID 或 codex://threads/ 链接" : "模型名称";
                System.Windows.Automation.AutomationProperties.SetName(model,modelLabel.Text);
                modelLabel.Visibility = model.Visibility = provider.SelectedIndex == 0 || provider.SelectedIndex==5 ? Visibility.Collapsed : Visibility.Visible;
                pickRow.Visibility=web ? Visibility.Visible : Visibility.Collapsed;
                codexPicker.Visibility=provider.SelectedIndex==3 ? Visibility.Visible : Visibility.Collapsed;
                instantRow.Visibility=provider.SelectedIndex==5 ? Visibility.Visible : Visibility.Collapsed;
                keyLabel.Visibility = secret.Visibility = openai ? Visibility.Visible : Visibility.Collapsed;
                info.Text = provider.SelectedIndex==5 ? instantHelp : web ? "可粘贴聊天链接，或点「选择网页聊天」登录，在网页打开为桌宠准备的那一段。回到这里点「使用当前网页聊天」，再保存。" : provider.SelectedIndex == 3 ? "使用此电脑已登录的 Codex。手帐会显示该聊天最近的消息。点发送时会打开原聊天，核对目标后提交；聊天忙碌时可排队。桌宠命令仍可从手帐按钮使用。" : openai ? "发送时，最近六轮对话会交给 OpenAI API，费用由你的 API 账户承担。密钥仅保留在内存中，也可以使用环境变量 OPENAI_API_KEY。" :
                    provider.SelectedIndex == 2 ? "连接本机 127.0.0.1:11434。填写 Ollama 已下载的模型名，最近六轮对话会发送给本机服务。" : "角色使用内置台词回应，支持待办、时间和专注指令，所有操作都在本机完成。";
                if(provider.SelectedIndex==3)info.Text="可先检测此电脑的 Codex。粘贴你自己选择的陪伴专用聊天链接或 ID，核对标题后保存。保存后小屋会显示这段聊天最近的消息。";
            };
            provider.SelectionChanged += delegate { change(); }; change();
            save.Click += delegate
            {
                if (ChatGptBusy) { info.Text = "ChatGPT 正在同步或发送消息，请稍候再保存。"; return; }
                if (SharedBusy) { info.Text = "Codex 正在处理消息。请等处理结束，或先在手帐取消排队。"; return; }
                if (provider.SelectedIndex == 5){
                    try { BindInstant(pairingCode); }
                    catch(InvalidOperationException ex){info.Text=ex.Message;return;}
                }
                else if (provider.SelectedIndex == 4)
                {
                    string url = NormalizeChatGptUrl(model.Text);
                    if (url == null) {
                        info.Text = "请从自己的 ChatGPT 聊天地址栏复制 chatgpt.com/c/… 或 chatgpt.com/g/…/c/… 链接。公开分享页仅供阅读。";
                        model.Focus(); return;
                    }
                    try { BindChatGpt(url); }
                    catch (InvalidOperationException ex) { info.Text=ex.Message; return; }
                }
                else if (provider.SelectedIndex == 3)
                {
                    string id = NormalizeThreadId(model.Text);
                    if (id == null) { info.Text = "请输入有效的聊天 UUID 或 codex://threads/ 链接。"; model.Focus(); return; }
                    if (id!=codexPicker.PreviewedId && !(State.Provider=="codex" && id==State.LinkedThread)){
                        info.Text="请先点「核对聊天标题」，确认要连接的陪伴聊天。";return;
                    }
                    BindSharedChat(id);
                }
                else if (provider.SelectedIndex != 0 && string.IsNullOrWhiteSpace(model.Text)) { info.Text="请填写模型名称。"; model.Focus(); return; }
                else State.Provider = provider.SelectedIndex == 1 ? "openai" : provider.SelectedIndex == 2 ? "ollama" : "local";
                if (State.Provider == "openai") { State.OpenAIModel = model.Text.Trim(); sessionKey = secret.Password.Trim(); }
                else { sessionKey = ""; if (State.Provider == "ollama") State.OllamaModel = model.Text.Trim(); }
                chatGeneration++; history.Clear(); Save(); dialog.Close(); if (studio != null) studio.Refresh();
            };
            root.Children.Add(save); StudioWindow.ThemeConnectionDialog(dialog,State.NightMode);return dialog;
        }
    }
}
