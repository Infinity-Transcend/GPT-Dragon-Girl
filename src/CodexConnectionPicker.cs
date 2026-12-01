using System;
using System.Windows;
using System.Windows.Controls;

namespace Lunaria
{
    internal sealed class CodexConnectionPicker : WrapPanel
    {
        internal string PreviewedId { get; private set; }

        internal CodexConnectionPicker(ThreadReader reader, TextBox target, TextBlock status)
        {
            Margin=new Thickness(0,8,0,0);
            var probe=new Button { Content="检测本机 Codex", Padding=new Thickness(8,5,8,5) };
            var preview=new Button { Content="核对聊天标题", Padding=new Thickness(8,5,8,5), Margin=new Thickness(6,0,0,0) };
            Children.Add(probe);Children.Add(preview);
            target.TextChanged+=delegate { PreviewedId=null; };
            probe.Click+=async delegate {
                IsEnabled=false;
                status.Text="正在检测本机 Codex 连接…";
                try {
                    int count=await reader.ProbeAsync();
                    if(IsVisible)status.Text="已连接本机 Codex，可用模型 "+count+" 个。在 Codex 新建或打开你的陪伴专用聊天，复制其链接或 ID，粘贴到这里后点「核对聊天标题」。";
                }catch(Exception){if(IsVisible)status.Text="未能连接本机 Codex。请安装并打开 Codex 桌面端，完成登录后再检测。";}
                finally{IsEnabled=true;}
            };
            preview.Click+=async delegate {
                string id=Companion.NormalizeThreadId(target.Text);
                if(id==null){status.Text="请先粘贴你选定的陪伴聊天链接或 UUID。";target.Focus();return;}
                IsEnabled=false;PreviewedId=null;
                status.Text="正在读取你指定的聊天标题…";
                try {
                    string title=await reader.PreviewTitleAsync(id);
                    if(IsVisible && Companion.NormalizeThreadId(target.Text)==id){
                        PreviewedId=id;
                        status.Text="已找到「"+title+"」（…"+id.Substring(id.Length-8)+"）。请确认这是你的陪伴专用聊天，再点「保存连接」。";
                    }
                }catch(Exception){if(IsVisible)status.Text="无法核对此聊天。请检查 Codex 当前账户、聊天链接和客户端版本。";}
                finally{IsEnabled=true;}
            };
        }
    }
}
