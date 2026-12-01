using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        private StackPanel GamesPage()
        {
            var page=new StackPanel();
            var cards=new UniformGrid {Columns=2,Margin=new Thickness(-4,0,-4,6)};
            page.Children.Add(cards);
            cards.SizeChanged+=delegate { cards.Columns=cards.ActualWidth<380 ? 1 : 2; };
            var star=GameTile(cards,"journey-observatory","摘星小夜曲","点亮星位，接住一串星光。","开始摘星",delegate {app.Act("play");});
            var bell=GameTile(cards,"arcade-chimes","风铃回廊","听她敲一段旋律，再和她合奏。","走进回廊",delegate {app.OpenArcade(true);});
            GameTile(cards,"journey-musicbox","月窗电子琴","十六枚黑白琴键，可自由弹奏或跟谱合奏。","坐到琴前",app.OpenPiano).Text="B3 – D5";
            var water=GameTile(cards,"arcade-canal","月露花渠","旋转石渠，把泉水引到花圃。","走进花园",delegate {app.OpenArcade(false);});
            var sound=new StackPanel();
            var deviceNote=Label("",12,Muted);
            var percent=Label("",12,Muted);
            sound.Children.Add(Section("游戏音效",percent));
            var controls=new DockPanel {Margin=new Thickness(0,8,0,0)};
            var mute=Pill("",delegate {app.State.GameMuted=!app.State.GameMuted; if(app.State.GameMuted)app.CloseGameAudio();app.Save();Refresh();},false);
            DockPanel.SetDock(mute,Dock.Right);controls.Children.Add(mute);
            var test=Pill("试听风铃",delegate {
                app.Sound(GameCue.Note,2);
                if (!app.GameSoundReady) deviceNote.Text="暂时无法打开声音设备，请检查 Windows 的输出设备。";
                else deviceNote.Text="";
                Refresh();
            },false);
            DockPanel.SetDock(test,Dock.Right);controls.Children.Add(test);
            var volume=new Slider {Minimum=0,Maximum=100,Value=Math.Max(0,Math.Min(100,app.State.GameVolume)),TickFrequency=5,
                IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,12,0)};
            AutomationProperties.SetName(volume,"游戏音效音量");
            volume.ValueChanged+=delegate {app.State.GameVolume=(int)volume.Value; if(app.State.GameVolume==0)app.CloseGameAudio();app.Save();Refresh();};
            controls.Children.Add(volume);sound.Children.Add(controls);
            deviceNote.TextWrapping=TextWrapping.Wrap;sound.Children.Add(deviceNote);
            page.Children.Add(Card(sound));
            updates["games"]=delegate {
                star.Text="最高 "+app.State.HighScore+" 分";bell.Text="最高 "+app.State.ChimeBest+" 分";
                water.Text="最高 "+app.State.CanalBest+" 分";
                percent.Text=app.State.Quiet ? "安静模式" : app.State.GameMuted ? "已静音" : app.State.GameVolume+"%";
                mute.Content=app.State.GameMuted?"开启音效":"静音";AutomationProperties.SetName(mute,(string)mute.Content);
                test.IsEnabled=!app.State.GameMuted&&!app.State.Quiet&&app.State.GameVolume>0;
            };
            return page;
        }
        TextBlock GameTile(Panel row,string scene,string name,string desc,string button,Action play)
        {
            var box=new DockPanel {LastChildFill=true};
            var cover=new Image {Source=app.Art(scene),Height=105,Stretch=Stretch.UniformToFill};
            RenderOptions.SetBitmapScalingMode(cover,BitmapScalingMode.HighQuality);
            DockPanel.SetDock(cover,Dock.Top);box.Children.Add(cover);
            var copy=new StackPanel {Margin=new Thickness(13,11,12,12)};
            var title=Label(name,18,Ink,true);copy.Children.Add(title);
            var detail=Label(desc,13,Muted);detail.TextWrapping=TextWrapping.Wrap;detail.MinHeight=37;copy.Children.Add(detail);
            var record=Label("",12,Accent);copy.Children.Add(record);
            var enter=Pill(button,play,true);enter.Margin=new Thickness(0,10,0,0);copy.Children.Add(enter);
            box.Children.Add(copy);
            var frame=Frame(box,"#FFFFFF",Line,9,new Thickness(0));frame.Margin=new Thickness(4,0,4,9);
            row.Children.Add(frame);return record;
        }
    }
}
