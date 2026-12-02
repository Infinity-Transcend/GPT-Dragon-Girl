using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        StackPanel StickerPage()
        {
            var page=new StackPanel();
            var tools=new StackPanel();
            page.Children.Add(Card(tools));
            var summary=Label("",12,Muted);
            summary.HorizontalAlignment=HorizontalAlignment.Right;
            var filters=new Grid { Margin=new Thickness(0,9,0,7) };
            filters.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(172) });
            filters.ColumnDefinitions.Add(new ColumnDefinition());
            var groups=new ComboBox { MinHeight=31,FontFamily=FontUI,FontSize=13,
                VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0) };
            AutomationProperties.SetName(groups,"表情分类");
            var search=Entry("搜索表情名称、分类或编号",false);
            filters.Children.Add(groups);Grid.SetColumn(search,1);filters.Children.Add(search);
            tools.Children.Add(filters);
            var info=Label("点击复制图片，或拖到聊天输入框。右键可复制原文件。",12,Muted);
            info.TextWrapping=TextWrapping.Wrap;
            AutomationProperties.SetName(info,"表情操作提示");
            var guidance=new DockPanel();
            DockPanel.SetDock(summary,Dock.Right);guidance.Children.Add(summary);
            guidance.Children.Add(info);tools.Children.Add(guidance);
            List<ChatSticker> items;
            try { items=ChatSticker.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"stickers")); }
            catch(Exception ex) {
                if(!StickerError(ex)) throw;
                info.Text="表情册未能加载，请完整解压测试包中的 stickers 文件夹。";
                return page;
            }
            groups.Items.Add("全部分类");
            foreach(string group in items.Select(s=>s.Group).Distinct()) groups.Items.Add(group);
            groups.SelectedIndex=0;
            var pager=new DockPanel { Margin=new Thickness(1,8,0,3) };
            var buttons=new StackPanel {Orientation=Orientation.Horizontal};
            DockPanel.SetDock(buttons,Dock.Right);pager.Children.Add(buttons);
            var numbers=Label("",13,Muted);pager.Children.Add(numbers);page.Children.Add(pager);
            var tiles=new UniformGrid {Columns=4,Margin=new Thickness(-3,0,-3,4)};
            AutomationProperties.SetName(tiles,"表情结果");
            tiles.SizeChanged+=delegate {tiles.Columns=tiles.ActualWidth>=650?5:tiles.ActualWidth>=460?4:3;};
            page.Children.Add(tiles);
            int index=0;
            const int pageSize=20;
            var filtered=items;
            Action render=null;
            var back=Pill("上一页",delegate {index--;render();},false);
            var next=Pill("下一页",delegate {index++;render();},false);
            buttons.Children.Add(back);buttons.Children.Add(next);
            render=delegate {
                int count=(filtered.Count+pageSize-1)/pageSize;
                index=Math.Max(0,Math.Min(index,count-1));
                back.IsEnabled=index>0;next.IsEnabled=index+1<count;
                numbers.Text=count==0?"没有找到匹配的表情":string.Format("第 {0} / {1} 页　共 {2} 张",index+1,count,filtered.Count);
                tiles.Children.Clear();
                foreach(var sticker in filtered.Skip(index*pageSize).Take(pageSize))
                    tiles.Children.Add(StickerTile(sticker,info));
            };
            Action filter=delegate {
                string group=groups.SelectedIndex<=0?null:(string)groups.SelectedItem;
                string query=search.Text.Trim();
                filtered=items.Where(sticker=>sticker.Matches(group,query)).ToList();
                index=0;render();
            };
            groups.SelectionChanged+=delegate {filter();};search.TextChanged+=delegate{filter();};
            summary.Text=string.Format("{0} 个分类 · {1} 张",groups.Items.Count-1,items.Count);
            render();return page;
        }

        static bool StickerError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is FileFormatException ||
                error is ExternalException || error is InvalidDataException || error is NotSupportedException;
        }

        Button StickerTile(ChatSticker sticker,TextBlock info)
        {
            var button=ButtonShell(sticker.Title,false);
            button.Margin=new Thickness(3);button.Padding=new Thickness(3,5,3,5);
            var tile=new StackPanel();
            var thumbnail=new Image {Height=96,Stretch=Stretch.Uniform,IsHitTestVisible=false};
            RenderOptions.SetBitmapScalingMode(thumbnail,BitmapScalingMode.HighQuality);
            try { thumbnail.Source=sticker.Load(156); }
            catch(Exception ex) { if(!StickerError(ex))throw; }
            tile.Children.Add(thumbnail);
            var caption=Label(sticker.Title,12,Ink);
            caption.TextTrimming=TextTrimming.CharacterEllipsis;caption.TextAlignment=TextAlignment.Center;
            tile.Children.Add(caption);button.Content=tile;
            AutomationProperties.SetName(button,"表情 "+sticker.Id+" "+sticker.Title);
            button.ToolTip=sticker.Group+" · "+sticker.Id+"　"+sticker.Title;
            Action<bool> copy=file=>{
                try {
                    Clipboard.SetDataObject(file?sticker.FileTransfer():sticker.ImageTransfer(),true);
                    info.Text="已复制"+(file?"文件":"图片")+"「"+sticker.Title+"」，到聊天框按 Ctrl+V 粘贴。";
                    caption.Text="已复制 · "+sticker.Title;
                } catch(Exception ex) {
                    if(!StickerError(ex))throw;
                    info.Text="复制失败。请确认原图存在，并稍后再试。";
                }
            };
            Point start=new Point();
            bool armed=false,dragged=false;
            button.PreviewMouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(button);armed=true;dragged=false;};
            button.PreviewMouseLeftButtonUp+=delegate {armed=false;};
            button.PreviewMouseMove+=(s,e)=>{
                if(!armed || e.LeftButton!=MouseButtonState.Pressed)return;
                var movement=e.GetPosition(button)-start;
                if(Math.Abs(movement.X)<SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(movement.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                armed=false;dragged=true;button.ReleaseMouseCapture();
                try {
                    var result=DragDrop.DoDragDrop(button,sticker.FileTransfer(),DragDropEffects.Copy);
                    if(result==DragDropEffects.Copy)info.Text="已拖出「"+sticker.Title+"」。";
                } catch(Exception ex) {if(!StickerError(ex))throw;info.Text="无法拖出这张原图。";}
                finally {dragged=false;}
            };
            button.Click+=delegate {if(!dragged)copy(false);};
            var menu=new ContextMenu();
            var imageItem=new MenuItem {Header="复制图片"};
            var fileItem=new MenuItem {Header="复制原文件"};
            var locate=new MenuItem {Header="打开文件位置"};
            imageItem.Click+=delegate{copy(false);};fileItem.Click+=delegate{copy(true);};
            locate.Click+=delegate{
                try { Process.Start("explorer.exe","/select,\""+sticker.FileName+"\""); }
                catch(System.ComponentModel.Win32Exception){info.Text="无法打开文件位置。";}
            };
            menu.Items.Add(imageItem);menu.Items.Add(fileItem);menu.Items.Add(locate);
            button.ContextMenu=menu;return button;
        }
    }
}
