using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace Lunaria
{
    public partial class StudioWindow
    {
        static string TrackClock(double s) { var t=TimeSpan.FromSeconds(Math.Max(0,s)); return ((int)t.TotalMinutes)+":"+t.Seconds.ToString("00"); }
        private StackPanel MusicPage()
        {
            var music=app.Music;
            var page=new StackPanel { AllowDrop=true };
            var hero=new Grid { Height=165,ClipToBounds=true };
            hero.Children.Add(new Image {Source=app.Art("music-room"), Stretch=Stretch.UniformToFill});
            hero.Children.Add(new Border {Background=new LinearGradientBrush(Color.FromArgb(205,39,26,47),Color.FromArgb(8,39,26,47),0)});
            var intro=new StackPanel {Margin=new Thickness(22,12,20,16),VerticalAlignment=VerticalAlignment.Bottom};
            var status=Label("",13,"#EFDBD4",true);
            var title=Label("",28,"#FFFFFF",true);title.TextTrimming=TextTrimming.CharacterEllipsis;
            intro.Children.Add(status);intro.Children.Add(title);hero.Children.Add(intro);page.Children.Add(FrameHero(hero));

            var controls=new StackPanel();
            var meter=new DockPanel();
            var clockLabel=Label("0:00 / 0:00",12,Muted);
            DockPanel.SetDock(clockLabel,Dock.Right);meter.Children.Add(clockLabel);
            var seek=new Slider {Minimum=0,Maximum=1,IsMoveToPointEnabled=true,Margin=new Thickness(0,2,16,0)};
            AutomationProperties.SetName(seek,"播放进度"); meter.Children.Add(seek);controls.Children.Add(meter);
            var buttons=new WrapPanel {Margin=new Thickness(0,8,0,0)};
            var back=Pill("上一首",delegate{music.Step(-1); Refresh();},false);
            var play=Pill("播放",delegate{music.Toggle(); Refresh();},true);
            var next=Pill("下一首",delegate{music.Step(1); Refresh();},false);
            var mode=Pill("",delegate {music.CycleMode();Refresh();},false);
            mode.ToolTip="切换顺序播放、列表循环、单曲循环或随机播放";
            foreach(var b in new[]{back,play,next,mode}) buttons.Children.Add(b);
            var volume=new Slider {Width=91,Minimum=0,Maximum=100,Value=app.State.MusicVolume,Margin=new Thickness(7,0,2,0),VerticalAlignment=VerticalAlignment.Center,IsMoveToPointEnabled=true};
            AutomationProperties.SetName(volume,"音乐音量");
            buttons.Children.Add(Label("音量",12,Muted));buttons.Children.Add(volume);
            var level=Label(app.State.MusicVolume+"%",12,Muted);buttons.Children.Add(level);
            controls.Children.Add(buttons);
            var error=Label("",13,"#8F454B");error.TextWrapping=TextWrapping.Wrap;controls.Children.Add(error);
            var playerFrame=Card(controls);playerFrame.Margin=new Thickness(0,9,0,12);page.Children.Add(playerFrame);
            page.Children.Add(KugouCard());

            var library=new StackPanel();
            var count=Label("",12,Muted);library.Children.Add(Section("本地曲库",count));
            var bar=new WrapPanel { Margin=new Thickness(0,6,0,5)};
            library.Children.Add(bar);
            var info=Label("",12,Muted); info.TextWrapping=TextWrapping.Wrap;
            var list=new ListBox {MaxHeight=253,BorderThickness=new Thickness(0),Background=Brush("#FAF8FC"),FontFamily=FontUI,FontSize=14};
            AutomationProperties.SetName(list,"本地曲目");list.DisplayMemberPath="Name";list.SelectedValuePath="Path";
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            Action<string[]> import=delegate(string[] files) {
                int added=music.Import(files);info.Text=added>0 ? "已添加 "+added+" 首。" : "没有新增曲目。可选 MP3、WAV、FLAC、M4A、AAC 或 WMA。"; Refresh();
            };
            var add=Pill("＋ 导入音乐",delegate {
                var picker=new OpenFileDialog {Title="选择本地音乐",Multiselect=true,Filter="音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma"};
                if(picker.ShowDialog(this)==true) import(picker.FileNames);
            },true);
            bar.Children.Add(add);
            Action playSelected=delegate {var selected=list.SelectedValue as string;if(selected!=null) music.Play(selected);Refresh();};
            var apply=Pill("播放选中曲目",playSelected,false);
            var remove=Pill("移出曲库",delegate {var selected=list.SelectedValue as string;if(selected!=null) music.Remove(selected);Refresh();},false);
            remove.ToolTip="原文件保留在电脑上";
            bar.Children.Add(apply);bar.Children.Add(remove);
            list.SelectionChanged+=delegate {apply.IsEnabled=remove.IsEnabled=list.SelectedItem!=null;};
            list.MouseDoubleClick+=delegate {playSelected();};
            list.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter){playSelected();e.Handled=true;}};
            library.Children.Add(list);library.Children.Add(info);
            library.Children.Add(Label("可把音乐文件拖到这里。曲目从本机原位置播放。",12,Muted));
            page.Children.Add(Card(library));
            page.PreviewDragOver+=delegate(object sender,DragEventArgs e){
                e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;
            };
            page.Drop+=delegate(object sender,DragEventArgs e){var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null) import(paths);e.Handled=true;};
            bool syncing=false;
            seek.ValueChanged+=delegate {if(!syncing && !seek.IsMouseCaptureWithin) music.Seek(seek.Value);};
            seek.LostMouseCapture+=delegate {if(!syncing) music.Seek(seek.Value);};
            volume.ValueChanged+=delegate {music.SetVolume((int)Math.Round(volume.Value));level.Text=app.State.MusicVolume+"%";};
            volume.LostMouseCapture+=delegate {app.Save();};
            volume.KeyUp+=delegate {app.Save();};
            int lastRevision=-1;
            string shownTrack=null;
            updates["music"]=delegate {
                var files=app.State.MusicFiles;
                bool any=files.Count>0;
                bool changed=shownTrack!=app.State.SelectedTrack;
                shownTrack=app.State.SelectedTrack;
                title.Text=any ? Path.GetFileNameWithoutExtension(shownTrack) : "还没有导入歌曲";
                status.Text=music.Loading?"正在打开":music.Playing?"正在播放":music.Ready?"已暂停":app.PetName+"的唱片室";
                play.Content=music.Playing?"暂停":music.Loading?"播放 / 暂停":"播放";
                AutomationProperties.SetName(play,(string)play.Content);play.IsEnabled=back.IsEnabled=next.IsEnabled=any;
                mode.Content=LocalMusic.Modes[app.State.MusicRepeat]; AutomationProperties.SetName(mode,(string)mode.Content);
                error.Text=music.Problem??"";error.Visibility=error.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
                count.Text=files.Count+" 首";
                if(lastRevision!=music.Revision) {
                    if(list.Items.Count!=files.Count || !list.Items.Cast<SongItem>().Select(s=>s.Path).SequenceEqual(files)) {
                        var selected=list.SelectedValue as string;
                        list.ItemsSource=files.Select(s=>new SongItem {Name=Path.GetFileNameWithoutExtension(s),Path=s}).ToList();
                        list.SelectedValue=selected;
                    }
                    if(changed || list.SelectedValue==null) list.SelectedValue=shownTrack;
                    lastRevision=music.Revision;
                }
                apply.IsEnabled=remove.IsEnabled=list.SelectedValue!=null;
                list.Visibility=any?Visibility.Visible:Visibility.Collapsed;
                double duration=music.Duration, pos=music.Position;
                syncing=true;
                try {
                    seek.IsEnabled=duration>0;
                    if(!seek.IsMouseCaptureWithin){seek.Maximum=Math.Max(1,duration);seek.Value=Math.Min(seek.Maximum,pos);}
                } finally {syncing=false;}
                clockLabel.Text=TrackClock(pos)+" / "+TrackClock(duration);
            };
            return page;
        }
        private sealed class SongItem { public string Name {get;set;} public string Path {get;set;} }
    }
}
