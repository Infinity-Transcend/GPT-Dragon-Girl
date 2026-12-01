using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Lunaria
{
    public partial class StudioWindow
    {
        private StackPanel WeatherPage()
        {
            var page = new StackPanel();
            var places = new WrapPanel { Margin = new Thickness(0,0,0,7) };
            page.Children.Add(places);
            var hero = new Grid {Height = 198, ClipToBounds = true};
            var backdrop = new Image { Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(backdrop,BitmapScalingMode.HighQuality);
            hero.Children.Add(backdrop);
            hero.Children.Add(new Border {Background = new LinearGradientBrush(Color.FromArgb(216,29,35,55),Color.FromArgb(8,45,40,65),0)});
            var sky = new StackPanel {Margin=new Thickness(24,10,22,14),VerticalAlignment=VerticalAlignment.Center};
            hero.Children.Add(sky);
            var region = Label("",13,"#F3E7E1",true);
            var temperature = Label("",38,"#FFFFFF",true);
            var detail = Label("",14,"#FFF9F6");
            detail.TextWrapping = TextWrapping.Wrap;
            var observed = Label("",12,"#F1EAED");
            observed.Margin = new Thickness(0,8,0,0);
            sky.Children.Add(region); sky.Children.Add(temperature); sky.Children.Add(detail); sky.Children.Add(observed);
            page.Children.Add(FrameHero(hero));

            var toolbar = new WrapPanel {Margin = new Thickness(0,7,0,4)};
            page.Children.Add(toolbar);
            var refresh = Pill("更新天气", async delegate { await app.RefreshWeather(true); Refresh(); }, false);
            toolbar.Children.Add(refresh);
            var comment = Label("",14,Accent);
            comment.TextWrapping = TextWrapping.Wrap; comment.Margin = new Thickness(4,1,4,9);
            comment.Visibility = Visibility.Collapsed;
            WeatherReport spokenReport=null; bool spokenFailed=false;
            var tell = Pill("问问她", delegate {
                var city=app.CurrentPlace;
                comment.Text=app.TellWeather(); comment.Visibility=Visibility.Visible;
                spokenReport=city==null ? null : city.Report;
                spokenFailed=city!=null && app.WeatherFailed(city);
            }, false);
            toolbar.Children.Add(tell);
            var remove = Pill("移除此地点", delegate { if (app.CurrentPlace != null) app.RemoveWeather(app.CurrentPlace); Refresh(); }, false);
            toolbar.Children.Add(remove);
            page.Children.Add(comment);
            var forecast = new UniformGrid {Columns=3,Margin=new Thickness(-3,1,-3,12)};
            page.Children.Add(forecast);

            var searchPanel = new StackPanel();
            searchPanel.Children.Add(Section("添加天气卡","城市或区县"));
            var search = new DockPanel {Margin=new Thickness(0,9,0,3)};
            searchPanel.Children.Add(search);
            var submit = ButtonShell("搜索",true);
            DockPanel.SetDock(submit,Dock.Right); submit.Margin = new Thickness(6,0,0,0); search.Children.Add(submit);
            var query = Entry("输入地名、拼音或纬度,经度",false);
            query.MaxLength = 120; search.Children.Add(query);
            var notice = Label("",12,Muted);
            notice.TextWrapping=TextWrapping.Wrap;
            searchPanel.Children.Add(notice);
            var matches = new WrapPanel();
            searchPanel.Children.Add(matches);
            page.Children.Add(Card(searchPanel));
            var credit = Label("天气与预报来自 ",12,Muted);
            credit.Margin = new Thickness(2,12,0,0);
            var source = new Hyperlink(new Run("Open-Meteo")) {NavigateUri=new Uri("https://open-meteo.com/"),Foreground=TextBrush(Accent)};
            source.RequestNavigate += delegate { try { System.Diagnostics.Process.Start("https://open-meteo.com/"); } catch (System.ComponentModel.Win32Exception) {} };
            credit.Inlines.Add(source); credit.Inlines.Add(new Run("　·　气温单位 °C")); page.Children.Add(credit);

            int edit = 0;
            query.TextChanged += delegate { edit++; notice.Text = ""; matches.Children.Clear(); submit.IsEnabled = !string.IsNullOrWhiteSpace(query.Text); };
            submit.IsEnabled = false;
            Func<Task> searchCity = async delegate {
                string term=query.Text.Trim();
                if (term.Length < 2) { notice.Text="请至少输入两个字，也可以使用拼音。"; return; }
                int request = ++edit;
                submit.IsEnabled=false; notice.Text="正在查找地点…"; matches.Children.Clear();
                try {
                    var found = await WeatherFeed.Search(term);
                    if (request != edit) return;
                    notice.Text=found.Count == 0 ? "未找到匹配地点。可以试试拼音，或直接输入纬度,经度。" : "选择地点即可添加";
                    foreach (var candidate in found) {
                        string label = candidate.Name + (string.IsNullOrWhiteSpace(candidate.Region) ? "" : " · " + candidate.Region);
                        var option = Pill(label, delegate { app.SelectWeather(candidate); query.Clear(); Refresh(); }, false);
                        matches.Children.Add(option);
                    }
                } catch (Exception e) {
                    if (!Companion.WeatherError(e)) throw;
                    if (request == edit) notice.Text="未能连接地点服务。可以重试，也可输入纬度,经度直接添加。";
                } finally { if (request==edit) submit.IsEnabled=true; }
            };
            submit.Click+=async delegate { await searchCity(); };
            query.KeyDown+=async delegate(object sender,KeyEventArgs e) {
                if (e.Key == Key.Enter && !ImeComposing(e) && submit.IsEnabled) { e.Handled=true; await searchCity(); }
            };

            int last=-1;
            updates["weather"] = delegate {
                if (IsVisible) app.AutoRefreshWeather();
                if (last == app.WeatherRevision) return;
                last=app.WeatherRevision;
                var active=app.CurrentPlace;
                var r=active==null ? null : active.Report;
                if (comment.Tag != active) { comment.Tag=active; comment.Visibility=Visibility.Collapsed; }
                else if (comment.Visibility==Visibility.Visible && (spokenReport!=r || (active!=null && app.WeatherFailed(active))!=spokenFailed))
                    comment.Visibility=Visibility.Collapsed;
                places.Children.Clear();
                places.Visibility = active==null ? Visibility.Collapsed : Visibility.Visible;
                foreach (var city in app.State.WeatherPlaces) {
                    string title = app.State.WeatherPlaces.Count(p => p.Name == city.Name) > 1 ? city.Name + " · " + city.Region : city.Name;
                    var tab=Pill(title,delegate {app.SelectWeather(city); Refresh();},city==active);
                    tab.ToolTip=city.Region; places.Children.Add(tab);
                }
                backdrop.Source=app.Art("sky-"+WeatherFeed.Scene(r));
                toolbar.Visibility = active==null ? Visibility.Collapsed : Visibility.Visible;
                tell.IsEnabled = r != null;
                refresh.IsEnabled=!app.WeatherBusy(active);
                refresh.Content=app.WeatherBusy(active) ? "更新中…" : "更新天气";
                region.Text=active==null ? "窗边天气" : active.Name + "　" + active.Region;
                temperature.Text=active==null ? "尚未添加地点" : r==null ? "等待天气数据" : WeatherFeed.Degrees(r.Temperature) + "  " + WeatherFeed.Summary(r.Code);
                detail.Text=active==null ? "添加你想关心的城市，就能看到当地气温和三日预报。" :
                    r==null ? (app.WeatherFailed(active) ? "天气服务暂时未连通，可以点击更新重试。" : "正在取回当地预报。") :
                    "体感 " + WeatherFeed.Degrees(r.Feels) + "　·　湿度 " + r.Humidity + "%　·　风速 " + r.Wind.ToString("0.#") + " km/h";
                observed.Text = r == null ? "" : (app.WeatherFailed(active) ? "更新失败，显示上次数据　" : r.Fresh ? "" : "上次数据　") +
                    "当地时间 " + r.LocalTime.Replace('T',' ');
                observed.Visibility=observed.Text.Length==0 ? Visibility.Collapsed : Visibility.Visible;
                forecast.Children.Clear();
                forecast.Visibility = r==null || r.Days.Count==0 ? Visibility.Collapsed : Visibility.Visible;
                if (r != null) foreach (var day in r.Days) {
                    var card = new StackPanel();
                    DateTime date;
                    string dateLabel=DateTime.TryParseExact(day.Date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) ?
                        date.ToString("M/d  ddd",CultureInfo.GetCultureInfo("zh-CN")) : day.Date;
                    card.Children.Add(Label(dateLabel,12,Muted));
                    card.Children.Add(Label(WeatherFeed.Summary(day.Code),17,Ink,true));
                    card.Children.Add(Label(WeatherFeed.Degrees(day.Low)+" ～ "+WeatherFeed.Degrees(day.High),13,Accent));
                    var frame=Card(card);frame.Margin=new Thickness(3); forecast.Children.Add(frame);
                }
            };
            return page;
        }
    }

    public sealed partial class Companion
    {
        internal static bool IsWeatherQuestion(string text)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(text, @"^(今天|现在|当地)?(的)?(天气(怎么样|如何)?|气温(多少(度)?)?|多少度|温度(多少(度)?)?)[啊呀吗？?！!。]*$");
        }
        internal string WeatherWords()
        {
            string pose;
            return WeatherWords(out pose);
        }
        private string WeatherWords(out string pose)
        {
            var p=CurrentPlace;
            pose="map";
            if (p==null) return "你想知道哪里的天气？在「窗边天气」里添一张喜欢的城市卡吧。";
            var r=p.Report;
            if (r==null) return "我还没有取到"+p.Name+"的天气。要一起去窗边点一下更新吗？";
            bool fresh=r.Fresh && !WeatherFailed(p);
            string advice="我把上次的天气卡夹在这里了，更新后再一起看看。";
            if(fresh) {pose=voice.WeatherGesture(r);advice=voice.WeatherActionLine(r,pose);}
            string time=r.LocalTime!=null && r.LocalTime.Length>=16 ? r.LocalTime.Substring(11,5) : "";
            return (fresh ? "" : "这是上次取到的数据。") + p.Name+"当地 "+time+"，"+
                WeatherFeed.Summary(r.Code)+"，气温 "+WeatherFeed.Degrees(r.Temperature)+"C，体感 "+WeatherFeed.Degrees(r.Feels)+"C。"+advice;
        }
        internal string TellWeather()
        {
            string pose;
            string line=WeatherWords(out pose);
            if(CurrentPlace!=null && CurrentPlace.Report!=null && CurrentPlace.Report.Fresh) Save();
            if(pet!=null && !State.Quiet && !State.Sleeping && FocusStatus=="idle" && !SceneRunning && !pet.Flying)
                pet.Say(line,pose);
            return line;
        }
    }
}
