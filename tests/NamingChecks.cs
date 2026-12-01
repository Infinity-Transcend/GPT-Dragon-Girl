using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckNaming(string profile)
        {
            string folder=Path.Combine(profile,"naming");
            var app=new Companion(folder);
            var studio=new StudioWindow(app);
            try {
                studio.ShowActivated=false; studio.Show(); studio.UpdateLayout();
                var root=(FrameworkElement)studio.Content;
                var draft=FindChild<TextBox>(root,t=>AutomationProperties.GetName(t)=="给桌宠发消息");
                const string original="龙娘、月光，都是我手写的。";
                const string name="星<&🌙>";
                draft.Text=original;
                studio.ShowPage("settings");studio.UpdateLayout();
                var input=FindChild<TextBox>(root,t=>AutomationProperties.GetName(t)=="桌宠名字");
                var save=FindChild<Button>(root,b=>Equals(b.Content,"保存名字"));
                Expect(input.Text==PetState.DefaultName,"A clean profile offers a name in settings");
                input.Text="  "+name+"  ";save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                studio.ShowPage("home");studio.UpdateLayout();
                Expect(studio.Title==name+" · 陪伴小屋" && FindChild<TextBlock>(root,t=>t.Text=="和"+name+"说说话")!=null &&
                    draft.Text==original,"Renaming updates existing titles and the conversation without rewriting the current draft");
                var reopened=new Companion(folder);
                Expect(reopened.PetName==name && reopened.Reply("你叫什么名字").Contains(name) &&
                    ActionScene.Requested(name+"，请给我跳支舞吧！",name).Key=="ribbon","Unicode nickname round-trips in XML, offline replies and action commands");
                string wire=Companion.ComposePetMessage(original,true,"",name);
                Expect(wire.Contains("你的名字是「"+name+"」") && Companion.UserFacingText(wire)==original,
                    "Shared chat gets the configured identity and keeps the original message literal");
                foreach(var invalid in new[]{"","  ",new string('星',17),"星\n月","星\u0001","\ud800"}) {
                    if(app.RenamePet(invalid)==null || app.PetName!=name) throw new InvalidOperationException("Invalid name changed the profile");
                }
                Expect(new Companion(folder).PetName==name,"Blank, overlong, control and malformed Unicode names preserve the saved nickname");
                var code=NativeInstantChatBridge.NewPairingCode();
                reopened.BindInstant(code);
                var pairing=NativeInstantChatBridge.PairingPrompt(code,reopened.State.InstantPairingName);
                reopened.RenamePet("白露");
                var paired=new Companion(folder);
                Expect(paired.PetName=="白露" && paired.State.InstantPairingCode==code &&
                    pairing.Contains(name) && NativeInstantChatBridge.PairingPrompt(code,paired.State.InstantPairingName)==pairing,
                    "Changing a paired pet's name keeps its original desktop chat identity across restarts");
                Expect(new PetState().CharacterName==PetState.DefaultName,"An independent profile keeps its own default identity");
            }finally {
                studio.Close();
                foreach(string file in new[]{"companion.xml","companion.xml.bak","companion.xml.tmp"})File.Delete(Path.Combine(folder,file));
                if(Directory.Exists(folder))Directory.Delete(folder);
            }
        }
    }
}
