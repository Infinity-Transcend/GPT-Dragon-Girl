using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Lunaria
{
    internal static partial class Checks
    {
        static void CheckStickerRoom(string profile)
        {
            var catalogue=ChatSticker.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"stickers"));
            Expect(catalogue.Count==500 && catalogue.Select(s=>s.Group).Distinct().Count()==21 &&
                catalogue.All(s=>File.Exists(s.FileName)),"The portable sticker library has all 500 original files in 21 categories");
            var original=catalogue.Single(s=>s.Id=="009");
            var transfer=original.ImageTransfer();
            var png=(MemoryStream)transfer.GetData("PNG",false);
            var dib=(MemoryStream)transfer.GetData(DataFormats.Dib,false);
            Expect(png.ToArray().SequenceEqual(File.ReadAllBytes(original.FileName)) &&
                BitConverter.ToInt32(dib.ToArray(),4)==512 && original.FileTransfer().GetFileDropList()[0]==original.FileName,
                "Stickers offer the exact PNG, a Windows bitmap and a real source path for file drop");
            string folder=Path.Combine(profile,"sticker-room");
            var app=new Companion(folder);
            var house=new StudioWindow(app);
            try{
                house.ShowActivated=false;house.Show();house.ShowPage("stickers");house.UpdateLayout();
                var grid=FindChild<UniformGrid>(house,g=>AutomationProperties.GetName(g)=="表情结果");
                var groups=FindChild<ComboBox>(house,g=>AutomationProperties.GetName(g)=="表情分类");
                var search=FindChild<TextBox>(house,g=>AutomationProperties.GetName(g)=="搜索表情名称、分类或编号");
                var next=FindChild<Button>(house,g=>g.IsVisible && AutomationProperties.GetName(g)=="下一页");
                string first=AutomationProperties.GetName(grid.Children[0]);
                next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Expect(grid.Children.Count==20 && AutomationProperties.GetName(grid.Children[0])!=first,"Sticker pagination loads a different set of thumbnails");
                groups.SelectedIndex=1;search.Text="009";
                Expect(grid.Children.Count==1 && AutomationProperties.GetName(grid.Children[0]).Contains("早呀"),
                    "Filtering the actual sticker room by category and number resolves the original picture");
                groups.SelectedIndex=2;
                Expect(grid.Children.Count==0 && !next.IsEnabled,"Changing category preserves search and handles an empty result");
            }finally{
                house.Close();
                if(Directory.Exists(folder)) {
                    foreach(string suffix in new[]{"",".bak",".tmp"})File.Delete(Path.Combine(folder,"companion.xml"+suffix));
                    Directory.Delete(folder);
                }
            }
        }
    }
}
