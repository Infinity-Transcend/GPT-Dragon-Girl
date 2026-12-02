using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;

namespace Lunaria
{
    internal static class NativeInstantChecks
    {
        static NativeInstantSurface.Part Part(ControlType type,string name,string css="")
        {
            return new NativeInstantSurface.Part { ControlType=type,Name=name,ClassName=css };
        }
        internal static void Run(Action<bool,string> expect)
        {
            string code=NativeInstantChatBridge.NewPairingCode();
            string prompt=NativeInstantChatBridge.PairingPrompt(code);
            expect(NativeInstantChatBridge.IsPairingCode(code) && !NativeInstantChatBridge.IsPairingCode(Guid.Empty.ToString("N")) &&
                !NativeInstantChatBridge.IsPairingCode("示例会话标题") && prompt.Contains(code),
                "Native Instant pairing uses a unique full-length marker independent of a guessed conversation name");
            expect(NativeInstantSurface.IsInstantStatus("即时，第 1 项，共 5 项。") &&
                NativeInstantSurface.IsInstantStatus("Instant, item 1 of 5.") &&
                !NativeInstantSurface.IsInstantStatus("低，第 2 项，共 5 项。") && !NativeInstantSurface.IsInstantStatus("可切换到即时"),
                "Native model selection accepts the desktop effort announcement only for the active Instant level");

            string greeting="你好，打个招呼吧";
            string nickname="青岚";
            string young=NativeInstantChatBridge.PairingPrompt(code,nickname);
            string mature=NativeInstantChatBridge.PairingPrompt(code,nickname,true);
            expect(mature.Contains(nickname) && mature.Contains("温婉端庄") && !mature.Contains("有点腼腆") &&
                young.EndsWith("亲近而尊重我的节奏，偶尔写一个很轻的小动作。") &&
                young.Contains("温柔又有点腼腆"),"Native pairing opens in the selected form and preserves the original pairing wire");
            var bindingNames=NativeInstantSurface.PairingWireNames(code,nickname).ToArray();
            foreach(string opening in new[]{young,mature}){
                expect(bindingNames.Contains(opening) && bindingNames.Contains((opening+"\n"+greeting).Replace("\n"," ")) &&
                    !bindingNames.Contains(opening.Replace(nickname,"其他名字")),
                    "Instant recognizes only the matching pairing source regardless of current form");
                var sample=new List<SharedLine>{
                    new SharedLine{Id="invite",Role="user",Text=opening},
                    new SharedLine{Id="first",Role="user",Text=opening+"\r\n"+greeting},
                    new SharedLine{Id="answer",Role="assistant",Text="你好。"}
                };
                var visible=NativeInstantSurface.DisplayMessages(sample,code,nickname);
                expect(visible.Count==2 && visible[0].Text==greeting && visible[0].Id=="first",
                    "Both form-specific introductions are stripped without hiding the actual greeting");
            }
            string paragraph=new string('星',850)+"🌙";
            var parts=new List<NativeInstantSurface.Part>{
                Part(ControlType.Text,"随时可以开始。"),Part(ControlType.Text,"你说：","sr-only m-0"),
                Part(ControlType.Text,prompt+"\r\n"+greeting),Part(ControlType.Button,"复制消息"),
                Part(ControlType.Text,"ChatGPT 说：","sr-only"),Part(ControlType.Text,"晚上好。"),
                Part(ControlType.Text,"你说："),Part(ControlType.Text,paragraph),Part(ControlType.Button,"复制"),
                Part(ControlType.Text,"最新一条回复","sr-only"),Part(ControlType.Text,"你说：","sr-only"),
                Part(ControlType.Text,greeting),Part(ControlType.Button,"编辑消息"),
                Part(ControlType.Text,"你说：","sr-only"),Part(ControlType.Text,greeting),
                Part(ControlType.Button,"共享提示"),Part(ControlType.Edit,"询问 ChatGPT"),
                Part(ControlType.Text,"ChatGPT 说：","sr-only"),Part(ControlType.Text,"未发送的草稿")
            };
            var rows=NativeInstantSurface.ParseTranscript(parts);
            expect(rows.Count==4 && rows[0].Role=="user" && rows[1].Role=="assistant" &&
                rows[1].Text=="晚上好。\n你说：\n"+paragraph && rows[2].Id!=rows[3].Id,
                "Native transcript preserves long Unicode paragraphs, ordinary author-like text, and separate repeated turns while excluding drafts");
            var displayed=NativeInstantSurface.DisplayMessages(rows,code);
            expect(displayed.Count==4 && displayed[0].Text==greeting &&
                displayed[0].Id==NativeInstantSurface.ParseTranscript(parts)[0].Id,
                "The pairing greeting appears exactly once without its pairing preamble and keeps its stable receipt ID");
        }
    }
}
