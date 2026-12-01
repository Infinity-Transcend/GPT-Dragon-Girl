using System;
using System.Collections.Generic;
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
