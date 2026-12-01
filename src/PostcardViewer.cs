using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        Window largePostcard;
        private void OpenPostcard(TravelRoute place, Postcard card)
        {
            if(largePostcard!=null) largePostcard.Close();
            var viewer=CreatePostcard(place,card);
            viewer.Owner=this;
            largePostcard=viewer;
            viewer.Closed+=delegate {if(largePostcard==viewer)largePostcard=null;};
            viewer.Show();
        }
        internal Window CreatePostcard(TravelRoute place, Postcard card)
        {
            var viewer=new Window {Title=card.Title+" · 旅行明信片",FontFamily=FontUI,Background=Brush("#FCF8F0"),
                Width=Math.Min(725,SystemParameters.WorkArea.Width),Height=Math.Min(457,SystemParameters.WorkArea.Height),
                MinWidth=Math.Min(390,SystemParameters.WorkArea.Width),MinHeight=Math.Min(310,SystemParameters.WorkArea.Height),
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};
            var sheet=new DockPanel {Margin=new Thickness(18)};
            var footer=new DockPanel {Margin=new Thickness(0,12,0,0)};
            DockPanel.SetDock(footer,Dock.Bottom); sheet.Children.Add(footer);
            var close=Pill("收好",viewer.Close,false);
            DockPanel.SetDock(close,Dock.Right);footer.Children.Add(close);
            var flip=ButtonShell("翻面读信",true);
            DockPanel.SetDock(flip,Dock.Right);footer.Children.Add(flip);
            var origin=Label(place.Name+"  /  "+place.Place,13,Muted,true);
            origin.TextWrapping=TextWrapping.Wrap;footer.Children.Add(origin);
            var faces=new Grid();sheet.Children.Add(faces);viewer.Content=sheet;

            var front=new Grid {ClipToBounds=true,Background=Brush("#EFE7D9")};
            faces.Children.Add(front);
            var scene=new Image {Source=app.Art(place.Scene),Stretch=Stretch.UniformToFill};
            RenderOptions.SetBitmapScalingMode(scene,BitmapScalingMode.HighQuality);front.Children.Add(scene);
            front.Children.Add(new Border {Background=new LinearGradientBrush(Color.FromArgb(0,28,20,39), Color.FromArgb(195,28,20,39),90)});
            var faceTitle=Label(card.Title,32,"#FFF9EC",true);
            faceTitle.Margin=new Thickness(23);faceTitle.VerticalAlignment=VerticalAlignment.Bottom;
            faceTitle.TextWrapping=TextWrapping.Wrap;front.Children.Add(faceTitle);
            var stamp=new Image {Source=app.Art("postmark-"+card.Key),Stretch=Stretch.Uniform};
            var seal=Frame(stamp,"#FFFBF0","#B8A88E",0,new Thickness(4));
            seal.Width=76;seal.Height=76;seal.HorizontalAlignment=HorizontalAlignment.Right;seal.VerticalAlignment=VerticalAlignment.Top;
            seal.Margin=new Thickness(15);seal.RenderTransform=new RotateTransform(5,38,38);front.Children.Add(seal);
            var back=new StackPanel();var text=Label(card.Message,18,"#4B3C49");text.LineHeight=32;text.TextWrapping=TextWrapping.Wrap;
            back.Children.Add(Label(card.Title,23,Ink,true));text.Margin=new Thickness(0,16,0,14);back.Children.Add(text);
            var from=app.NameLabel(Label("",15,Accent,true),"{0}  手书");from.HorizontalAlignment=HorizontalAlignment.Right;back.Children.Add(from);
            var reverse=Frame(new ScrollViewer {Content=back,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"#FFFDF7","#DDCFBA",4,new Thickness(24));
            reverse.Visibility=Visibility.Collapsed;faces.Children.Add(reverse);
            flip.Click+=delegate {
                bool showBack=reverse.Visibility!=Visibility.Visible;
                front.Visibility=showBack?Visibility.Collapsed:Visibility.Visible;
                reverse.Visibility=showBack?Visibility.Visible:Visibility.Collapsed;
                flip.Content=showBack?"翻看风景":"翻面读信";AutomationProperties.SetName(flip,(string)flip.Content);
            };
            viewer.KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){viewer.Close();e.Handled=true;}};
            HouseTheme.Follow(viewer,this,app.State.NightMode);
            viewer.Background=HouseTheme.Brush("#FCF8F0",false,viewer);
            return viewer;
        }
    }
}
