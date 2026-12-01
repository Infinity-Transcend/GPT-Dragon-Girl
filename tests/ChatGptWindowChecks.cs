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
        private static void ChatGptWindowChecks(string profile)
        {
            string directory=Path.Combine(profile,"chatgpt-ui");
            var app=new Companion(directory);
            string first="https://chatgpt.com/c/"+Guid.NewGuid().ToString("D");
            string second="https://chatgpt.com/g/g-abcdef/c/"+Guid.NewGuid().ToString("D");
            string codex=Guid.NewGuid().ToString("D");
            var lines=new ChatGptBrowserSnapshot {Ready=true};
            int sends=0;
            var pending=new TaskCompletionSource<ChatGptBrowserDelivery>();
            app.ChatGptReadOverride=url=>Task.FromResult(lines);
            app.ChatGptSendOverride=(url,text)=>{sends++;return pending.Task;};
            app.BindSharedChat(codex);
            var studio=new StudioWindow(app);
            Window dialog=null;
            try {
                studio.ShowActivated=false; studio.Show(); studio.ShowPage("home"); studio.UpdateLayout();
                var home=(FrameworkElement)studio.Content;
                var input=FindChild<TextBox>(home,t=>AutomationProperties.GetName(t)=="给桌宠发消息");
                input.Text="Codex 的草稿";
                dialog=app.ChatSettingsWindow(); dialog.Show(); dialog.UpdateLayout();
                var form=(FrameworkElement)dialog.Content;
                var provider=FindChild<ComboBox>(form,c=>AutomationProperties.GetName(c)=="对话连接方式");
                var link=FindChild<TextBox>(form,t=>true);
                var save=FindChild<Button>(form,b=>Equals(b.Content,"保存连接"));
                provider.SelectedIndex=4;
                Expect(provider.Items.Count==6 && Equals(provider.SelectedItem,Companion.WebChatLabel) &&
                    app.State.Provider=="codex","Previewing ChatGPT in the fifth connection slot keeps the existing connection");
                link.Text=first.Replace("/c/","/share/");
                save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(dialog.IsVisible && app.State.Provider=="codex" && app.State.LinkedThread==codex,
                    "An invalid public share link leaves the original Codex binding intact");
                link.Text=first; save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                studio.Refresh(); studio.UpdateLayout();
                var sync=FindChild<Button>(home,b=>Equals(b.Content,"同步聊天"));
                var send=FindChild<Button>(home,b=>Equals(b.Content,"发送") && b.IsVisible);
                Expect(app.State.Provider=="chatgpt" && app.State.ChatGptUrl==first && app.State.LinkedThread==codex &&
                    input.Text=="" && sync!=null && sync.IsVisible && send!=null &&
                    !FindChild<Button>(home,b=>Equals(b.Content,"排队发送")).IsVisible,
                    "Saved web binding shows its own composer and sync controls without Codex queue controls");
                lines.Messages.Add(new SharedLine{Id="u",Role="user",Text="甲聊天的来信"});
                lines.Messages.Add(new SharedLine{Id="a",Role="assistant",Text="甲聊天的回信"});
                sync.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));studio.Refresh();studio.UpdateLayout();
                Expect(FindChild<TextBlock>(home,t=>t.IsVisible && t.Text=="甲聊天的回信")!=null,
                    "Syncing renders the bound ChatGPT transcript in the pet notebook");
                input.Text="核对后才重发";
                send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>sends==1,"outbound web composer",4000);
                input.Text="正在写的下一句";
                pending.SetResult(new ChatGptBrowserDelivery{Submitted=true,Confirmed=false,Status="请核对原聊天"});
                var review=FindChild<Button>(home,b=>Equals(b.Content,"已核对，允许再发"));
                var restore=FindChild<Button>(home,b=>Equals(b.Content,"取回上次原文"));
                PumpUntil(()=>{studio.Refresh();return app.ChatGptPending && review.IsEnabled && review.IsVisible;},
                    "uncertain web delivery state",4000);
                Expect(input.Text=="正在写的下一句" && !send.IsEnabled && restore.IsVisible && sends==1,
                    "An uncertain delivery preserves a newer draft, offers recovery, and prevents duplicate send");
                dialog=app.ChatSettingsWindow();dialog.Show();dialog.UpdateLayout();
                form=(FrameworkElement)dialog.Content;
                FindChild<TextBox>(form,t=>true).Text=second;
                FindChild<Button>(form,b=>Equals(b.Content,"保存连接")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(dialog.IsVisible && app.State.ChatGptUrl==first,
                    "The dialog explains an outstanding delivery before a rebind and keeps the original destination");
                dialog.Close();
                var reopened=new StudioWindow(new Companion(directory));
                try {
                    reopened.ShowActivated=false;reopened.Show();reopened.UpdateLayout();
                    var editor=FindChild<TextBox>((FrameworkElement)reopened.Content,t=>AutomationProperties.GetName(t)=="给桌宠发消息");
                    Expect(editor.Text=="核对后才重发","Reopening the notebook recovers an unresolved submission into the original web conversation");
                } finally {reopened.Close();}
                restore.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(input.Text=="核对后才重发","Restore returns the uncertain message in its original composer");
                review.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(!app.ChatGptPending && sends==1 && send.IsEnabled,"Acknowledging delivery unlocks sending without resubmitting");
                lines=new ChatGptBrowserSnapshot{Ready=true};
                app.BindChatGpt(second);studio.Refresh();studio.UpdateLayout();
                Expect(input.Text=="" && !restore.IsVisible && FindChild<TextBlock>(home,t=>t.IsVisible && t.Text=="甲聊天的回信")==null,
                    "Rebinding a different web conversation clears its predecessor's transcript, status and drafts");
                app.ChatGptSendOverride=(url,wire)=>{
                    if(url!=second || wire.Contains("甲聊天") || !wire.Contains("给乙的问候"))throw new InvalidOperationException("wrong outbound conversation");
                    lines.Messages.Add(new SharedLine{Id="u2",Role="user",Text=wire});
                    lines.Messages.Add(new SharedLine{Id="a2",Role="assistant",Text="乙聊天的回信"});
                    sends++;
                    return Task.FromResult(new ChatGptBrowserDelivery{Submitted=true,Confirmed=true,Status="已送达"});
                };
                input.Text="给乙的问候";send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                PumpUntil(()=>{studio.Refresh();studio.UpdateLayout();return FindChild<TextBlock>(home,t=>t.IsVisible && t.Text=="乙聊天的回信")!=null;},
                    "confirmed web response",4000);
                Expect(sends==2 && input.Text=="" && !app.ChatGptPending && !review.IsVisible &&
                    FindChild<TextBlock>(home,t=>t.IsVisible && t.Text=="给乙的问候")!=null,
                    "Confirmed send displays its user's message and assistant reply in the selected web chat");
                input.Text="乙聊天的草稿";app.BindSharedChat(codex);studio.Refresh();
                Expect(input.Text=="Codex 的草稿","Switching back restores only that Codex thread's draft");
                app.BindChatGpt(first);studio.Refresh();
                Expect(input.Text=="核对后才重发" && restore.IsVisible,
                    "Returning to the original web target restores both the composer draft and alternate draft");
            }
            finally {
                if(dialog!=null && dialog.IsVisible)dialog.Close();
                studio.Close();
                if(Directory.Exists(directory)){
                    foreach(string name in new[]{"companion.xml","companion.xml.bak","companion.xml.tmp"})
                        File.Delete(Path.Combine(directory,name));
                    Directory.Delete(directory);
                }
            }
        }
    }
}
