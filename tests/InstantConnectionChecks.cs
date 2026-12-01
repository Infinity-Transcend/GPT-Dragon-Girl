using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckInstantConnection(string profile)
        {
            string directory=Path.Combine(profile,"instant-ui");
            var app=new Companion(directory);
            var snapshot=new ChatGptBrowserSnapshot{Ready=true,Status="已连接即时聊天"};
            string work=Guid.NewGuid().ToString("D"), web="https://chatgpt.com/c/"+Guid.NewGuid().ToString("D");
            int nativeSends=0, otherReads=0, otherSends=0;
            app.ChatGptReadOverride=url=>{otherReads++;return Task.FromResult(new ChatGptBrowserSnapshot());};
            app.ChatGptSendOverride=(url,text)=>{otherSends++;return Task.FromResult(new ChatGptBrowserDelivery());};
            app.BindSharedChat(work);app.BindChatGpt(web);
            app.State.ChatGptPendingUrl=web;app.State.ChatGptPendingDraft="留在网页端的草稿";
            var studio=new StudioWindow(app);
            var dialog=app.ChatSettingsWindow();
            try{
                studio.ShowActivated=false;studio.Show();dialog.ShowActivated=false;dialog.Show();dialog.UpdateLayout();
                var form=(FrameworkElement)dialog.Content;
                var provider=FindChild<ComboBox>(form,c=>AutomationProperties.GetName(c)=="对话连接方式");
                provider.SelectedIndex=5;
                Expect(Equals(provider.SelectedItem,Companion.InstantLabel) && FindChild<Button>(form,b=>Equals(b.Content,"在空白聊天中配对")).IsVisible &&
                    app.State.Provider=="chatgpt","Desktop Instant has a separate pairing action before saving the choice");
                FindChild<Button>(form,b=>Equals(b.Content,"保存连接")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                string code=app.State.InstantPairingCode;
                app.InstantReadOverride=key=>{if(key!=code)throw new InvalidOperationException("Wrong pairing");
                    return Task.FromResult(snapshot);};
                app.InstantSendOverride=(key,text)=>{
                    if(key!=code || Companion.UserFacingText(text)!="看看翅膀" || !text.Contains("你的名字是「"+app.PetName+"」"))throw new InvalidOperationException("Wrong pet message");
                    snapshot.Messages.Add(new SharedLine{Id="one",Role="user",Text=text});
                    snapshot.Messages.Add(new SharedLine{Id="two",Role="assistant",Text="我的翅膀沾了一点星光。"});
                    nativeSends++;return Task.FromResult(new ChatGptBrowserDelivery{Submitted=true,Confirmed=true,Status="已送达"});
                };
                studio.Refresh();studio.UpdateLayout();
                var panel=(FrameworkElement)studio.Content;
                var input=FindChild<TextBox>(panel,t=>AutomationProperties.GetName(t)=="给桌宠发消息");
                Expect(input.Text=="" && !app.ChatGptPending && app.State.LinkedThread==work && app.State.ChatGptUrl==web,
                    "Instant has its own draft while keeping older Work and web bindings");
                snapshot.Ready=false;snapshot.Status="请打开专属即时聊天";
                Expect(app.ReplyAsync("写给她的悄悄话").GetAwaiter().GetResult()==snapshot.Status && nativeSends==0 && otherSends==0 && !app.ChatGptPending,
                    "An unavailable Instant conversation never redirects a message to Work, web, or the API");
                snapshot.Ready=true;snapshot.Status="已连接即时聊天";
                input.Text="看看翅膀";
                FindChild<Button>(panel,b=>Equals(b.Content,"发送") && b.IsVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>{studio.Refresh();return FindChild<TextBlock>(panel,t=>t.IsVisible && t.Text=="我的翅膀沾了一点星光。")!=null;},
                    "Native Instant conversation bubble",4000);
                Expect(nativeSends==1 && otherReads==0 && otherSends==0 && app.State.ChatGptPendingDraft=="留在网页端的草稿",
                    "Home sends and syncs solely through the desktop bridge without touching pending web delivery");
                string pendingWire=null;
                app.InstantSendOverride=(key,text)=>{pendingWire=text;return Task.FromResult(new ChatGptBrowserDelivery{Submitted=true,Status="待核对"});};
                app.ReplyAsync("暂待核对").GetAwaiter().GetResult();
                var saved=new Companion(directory);
                Expect(saved.State.Provider=="instant" && saved.State.InstantPairingCode==code && saved.TakeChatGptDraft()=="暂待核对",
                    "An uncertain Instant delivery survives restart in its original conversation");
                saved.BindChatGpt(web);
                Expect(saved.TakeChatGptDraft()=="留在网页端的草稿" && saved.ChatGptLines.Count==0 && saved.State.InstantPendingDraft=="暂待核对",
                    "Switching back to the web cannot mix native messages or clear the native receipt");
                saved.BindInstant(code);
                saved.InstantReadOverride=key=>Task.FromResult(snapshot);
                snapshot.Messages.Add(new SharedLine{Id="three",Role="user",Text=pendingWire});
                snapshot.Messages.Add(new SharedLine{Id="four",Role="assistant",Text="我收到啦。"});
                saved.RefreshChatGptAsync().GetAwaiter().GetResult();
                Expect(!saved.ChatGptPending && saved.State.ChatGptPendingDraft=="留在网页端的草稿","A later native reply reconciles the pending turn while preserving web delivery");
            }finally{
                if(dialog.IsVisible)dialog.Close();
                studio.Close();
                foreach(string name in new[]{"companion.xml","companion.xml.bak","companion.xml.tmp"})File.Delete(Path.Combine(directory,name));
                if(Directory.Exists(directory))Directory.Delete(directory);
            }
        }
    }
}
