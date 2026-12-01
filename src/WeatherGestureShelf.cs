using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Lunaria
{
    public partial class StudioWindow
    {
        private void FillWeatherShelf(StackPanel host,Action<Panel,string,string,string> tile,Dictionary<string,Border> tiles)
        {
            host.Children.Add(Label("四时日常",18,Ink,true));
            var tabs=new WrapPanel {Margin=new Thickness(0,5,0,4)};
            var grid=new UniformGrid {Columns=5,Margin=new Thickness(-4,0,-4,12)};
            grid.SizeChanged+=delegate {grid.Columns=Math.Max(3,Math.Min(5,(int)(grid.ActualWidth/126)));};
            host.Children.Add(tabs);host.Children.Add(grid);
            var buttons=new Dictionary<DailyAction.Shelf,Button>();
            Action<DailyAction.Shelf> select=delegate(DailyAction.Shelf shelf) {
                foreach(var action in DailyAction.All) tiles.Remove(action.Key);
                grid.Children.Clear();
                foreach(var action in shelf.Actions) tile(grid,action.Key,action.Title,action.Key);
                foreach(var tab in buttons) {
                    bool on=tab.Key==shelf;
                    tab.Value.Background=Brush(on ? Accent : Soft);tab.Value.Foreground=TextBrush(on ? "#FFFFFF" : Ink);
                }
            };
            foreach(var shelf in DailyAction.Shelves) {
                var item=shelf;var button=Pill(item.Name,delegate{select(item);},false);
                buttons.Add(item,button); tabs.Children.Add(button);
            }
            select(DailyAction.Shelves[0]);
        }
    }
}
