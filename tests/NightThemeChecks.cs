using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lunaria
{
    internal static partial class Checks
    {
        internal static void CheckNightTheme(Companion app,string previews)
        {
            Expect(!new PetState().NightMode,"New profiles start with daytime colours");
            var path=Path.Combine(Path.GetTempPath(),"龙娘-theme-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);
            var houseApp=new Companion(path);houseApp.State.Provider="local";
            var house=new StudioWindow(houseApp);
            try{
                house.Show();house.Activate();ThemeLayout(house);
                var edit=FindChild<TextBox>(house,t=>AutomationProperties.GetName(t)=="给桌宠发消息");
                edit.Text="还在写的问候";edit.Focus();edit.Select(2,3);
                var actual=Keyboard.FocusedElement;
                var shortcut=FindChild<Button>(house,b=>Equals(b.ToolTip,"开启黑夜模式"));
                shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ThemeLayout(house);
                Expect(edit.Text=="还在写的问候" && edit.SelectionStart==2 && edit.SelectionLength==3 &&
                    actual==Keyboard.FocusedElement && FocusManager.GetFocusedElement(house)==edit,"Live night switch preserves the composer, caret selection and focus");
                var back=(SolidColorBrush)((Grid)house.Content).Background;
                var title=FindChild<TextBlock>(house,t=>t.Text=="龙娘");
                var fg=(SolidColorBrush)title.Foreground;
                var hint=FindChild<TextBlock>(house,t=>t.Text.Contains("桌宠运行中"));
                Expect(back.Color==HouseTheme.Parse("#111115") && ContrastRatio(back.Color,fg.Color)>10 &&
                    ContrastRatio(back.Color,((SolidColorBrush)hint.Foreground).Color)>7,
                    "Real night house uses charcoal paper, high-contrast text and readable secondary labels");
                edit.Clear();edit.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
                house.ShowPage("home");ThemeLayout(house);NightSnapshot(house,"home-dark",previews);
                var bubble=FindChild<Border>(house,b=>b.ContextMenu!=null);
                var menu=bubble.ContextMenu;menu.PlacementTarget=bubble;menu.IsOpen=true;ThemeLayout(house);
                try{Expect(((SolidColorBrush)menu.Background).Color==HouseTheme.Parse("#252329"),"Chat copy popup uses night surfaces");}
                finally{menu.IsOpen=false;}
                house.ShowPage("journal");ThemeLayout(house);
                var memo=FindChild<TextBox>(house,t=>AutomationProperties.GetName(t)=="随手记");
                memo.Text="明天想去杏雨修伞铺。";memo.Focus();memo.Select(1,2);
                shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ThemeLayout(house);
                Expect(memo.Text=="明天想去杏雨修伞铺。" && memo.SelectionStart==1 && memo.SelectionLength==2 &&
                    ((SolidColorBrush)title.Foreground).Color==HouseTheme.Parse("#30293D"),
                    "Switching back restores daytime colours and preserves the journal editor");
                house.ShowPage("settings");ThemeLayout(house);
                var setting=FindChild<Button>(house,b=>AutomationProperties.GetName(b).StartsWith("黑夜模式，"));
                setting.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ThemeLayout(house);
                Expect(houseApp.State.NightMode && new Companion(path).State.NightMode && Equals(shortcut.ToolTip,"切换到日间模式"),
                    "Settings and title switch agree and night mode survives restart");
                NightSnapshot(house,"settings-dark",previews);
                var combo=FindChild<ComboBox>(house,c=>AutomationProperties.GetName(c)=="漫游频率");int selected=combo.SelectedIndex;
                combo.BringIntoView();ThemeLayout(house);
                combo.IsDropDownOpen=true;ThemeLayout(house);
                Expect(combo.IsDropDownOpen && selected==combo.SelectedIndex && (Color)ColorConverter.ConvertFromString("#F5F3F8")==((SolidColorBrush)combo.Foreground).Color,
                    "Night combo keeps selection, keyboard popup and light text");
                combo.IsDropDownOpen=false;
                foreach(string key in new[]{"home","gallery","echoes","games","music","stickers","travel","weather","planner","focus","journal","settings"}){
                    house.ShowPage(key);ThemeLayout(house);
                    var panel=FindChild<Border>(house,b=>b.IsVisible && b.CornerRadius.TopLeft>=10 &&
                        b.Background is SolidColorBrush && ((SolidColorBrush)b.Background).Color==HouseTheme.Parse("#202026"));
                    if(panel==null)throw new InvalidOperationException("No themed card on "+key);
                }
                Expect(true,"All twelve house pages honour night mode, including pages opened after the switch");
                var dialog=houseApp.ChatSettingsWindow();
                try{
                    dialog.Show();ThemeLayout(dialog);
                    var pick=FindChild<ComboBox>(dialog,c=>true);
                    var titleBlock=FindChild<TextBlock>(dialog,t=>t.Text=="对话连接");
                    Expect(ContrastRatio(((SolidColorBrush)dialog.Background).Color,((SolidColorBrush)titleBlock.Foreground).Color)>7 &&
                        ((SolidColorBrush)pick.Background).Color==HouseTheme.Parse("#29272F"),
                        "Connection dialog uses a charcoal dropdown and readable light type");
                }finally{dialog.Close();}
                var destination=TravelRoute.All[0];
                foreach(bool initiallyDark in new[]{true,false}){
                    var postcard=house.CreatePostcard(destination,destination.Cards[0]);
                    var story=house.CreateStoryReader();
                    try{
                        postcard.Owner=house;story.Owner=house;postcard.Show();story.Show();
                        ThemeLayout(postcard);ThemeLayout(story);
                        Expect((bool)postcard.GetValue(HouseTheme.NightProperty)==initiallyDark &&
                            (bool)story.GetValue(HouseTheme.NightProperty)==initiallyDark,
                            "Real postcard and story windows open in their owner's theme / "+initiallyDark);
                        shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ThemeLayout(postcard);ThemeLayout(story);
                        Expect((bool)postcard.GetValue(HouseTheme.NightProperty)!=initiallyDark &&
                            (bool)story.GetValue(HouseTheme.NightProperty)!=initiallyDark &&
                            (postcard.Resources.MergedDictionaries.Count>0)!=initiallyDark &&
                            (story.Resources.MergedDictionaries.Count>0)!=initiallyDark,
                            "Open postcard and story follow the owner's switch / "+initiallyDark);
                    }finally{postcard.Close();story.Close();}
                }
            }finally{
                house.Close();
                foreach(var file in Directory.GetFiles(path))File.Delete(file);
                Directory.Delete(path);
            }
        }
        static double ContrastRatio(Color a,Color b)
        {
            Func<byte,double> linear=raw=>{double v=raw/255.0;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);};
            Func<Color,double> luminance=c=>.2126*linear(c.R)+.7152*linear(c.G)+.0722*linear(c.B);
            return (Math.Max(luminance(a),luminance(b))+.05)/(Math.Min(luminance(a),luminance(b))+.05);
        }
        static void ThemeLayout(Window house)
        {
            house.UpdateLayout();house.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));house.UpdateLayout();
        }
        static void NightSnapshot(Window house,string name,string path)
        {
            if(string.IsNullOrEmpty(path))return;
            var root=(FrameworkElement)house.Content;
            var target=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(root.ActualWidth)),Math.Max(1,(int)Math.Ceiling(root.ActualHeight)),96,96,PixelFormats.Pbgra32);
            target.Render(root);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
            Directory.CreateDirectory(path);using(var file=File.Create(Path.Combine(path,name+".png")))png.Save(file);
        }
    }
}
