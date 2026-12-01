using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Lunaria
{
    internal static class WeatherChecks
    {
        internal const string Sample = @"{""current"":{""time"":""2026-12-01T15:15"",""temperature_2m"":12.5,""apparent_temperature"":10.3,""relative_humidity_2m"":72,""weather_code"":61,""is_day"":1,""wind_speed_10m"":8.4},""daily"":{""time"":[""2026-12-01"",""2026-12-02"",""2026-12-03""],""temperature_2m_min"":[8,10,-1],""temperature_2m_max"":[16,13,9],""weather_code"":[61,2,71]}}";
        internal static void Run(string profile, Action<bool,string> check)
        {
            var app=new Companion(profile);
            int requests=0;
            app.FetchForecast = url => {requests++; return Task.FromResult(Sample);};
            app.RefreshWeather(true).GetAwaiter().GetResult();
            check(app.CurrentPlace==null && app.State.WeatherPlaces.Count==0 && requests==0,"An empty weather card makes no network requests");
            var places=WeatherFeed.ParsePlaces(@"{""results"":[{""id"":1,""name"":""春城"",""admin1"":""南省"",""latitude"":25.1,""longitude"":109.2},{""id"":2,""name"":""春城"",""admin1"":""北省"",""latitude"":36,""longitude"":111},{""id"":3,""name"":""坏数据"",""latitude"":200,""longitude"":0}]}");
            check(places.Count==2 && places[0].Region!=places[1].Region,"Search results distinguish same-name places and reject invalid coordinates");
            var first=places[0]; var second=places[1];
            app.SelectWeather(first); app.SelectWeather(second); app.SelectWeather(first);
            check(app.CurrentPlace==first && app.State.WeatherPlaces.Count==2,"Multiple weather cards support switching without duplication");
            app.RefreshWeather(true).GetAwaiter().GetResult();
            app.RefreshWeather(false).GetAwaiter().GetResult();
            var restored=new Companion(profile);
            check(requests==1 && restored.CurrentPlace.Report.Days.Count==3 && restored.State.WeatherPlaces.Count==2 &&
                restored.CurrentPlace.Report.Feels==10.3 && restored.CurrentPlace.Report.Days[2].Low==-1,"Temperature, feels-like, forecast and selected city survive restart and a fresh cache suppresses refetch");
            app.FetchForecast=url => {throw new HttpRequestException("fixture");};
            app.RefreshWeather(true).GetAwaiter().GetResult();
            check(app.WeatherFailed(first) && app.WeatherWords().Contains("上次") && first.Report.Temperature==12.5,"Service failure preserves cached readings and marks them as previous data");
            app.SelectWeather(second);
            var delay=new TaskCompletionSource<string>();
            app.FetchForecast=url=>delay.Task;
            var waiting=app.RefreshWeather(true);
            app.RemoveWeather(second);
            delay.SetResult(Sample); waiting.GetAwaiter().GetResult();
            check(app.CurrentPlace==first && second.Report==null,"Removing a card in flight ignores its late response");
            app.RemoveWeather(first);
            check(new Companion(profile).CurrentPlace==null && app.State.WeatherPlaces.Count==0,"Deleting the last place returns to a persistent blank card");
            bool rejected=false;
            try {WeatherFeed.ParseForecast(@"{""current"":{""temperature_2m"":null}}");} catch (FormatException) {rejected=true;}
            check(rejected && WeatherFeed.ParsePlaces("{}").Count==0,"Incomplete weather data never becomes a fictitious zero reading");
            check(WeatherFeed.Search("91,120").Result.Count==0 && WeatherFeed.Search("40.5,-73.8").Result.Single().Valid,
                "Custom coordinates validate limits without a geocoding request");
        }
    }
    internal static partial class Checks
    {
        private static void WeatherWindowChecks(StudioWindow studio, Companion app, string snapshots)
        {
            studio.ShowPage("weather");
            var root=(FrameworkElement)studio.Content;
            var search=FindChild<TextBox>(root,t=>AutomationProperties.GetName(t).StartsWith("输入地名"));
            search.Text="31.22,121.45";
            FindChild<Button>(root,b=>Equals(b.Content,"搜索")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var location=FindChild<Button>(root,b=>AutomationProperties.GetName(b).Contains("自选坐标"));
            location.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            app.FetchForecast=url=>Task.FromResult(WeatherChecks.Sample);
            FindChild<Button>(root,b=>Equals(b.Content,"更新天气")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var ask=FindChild<Button>(root,b=>Equals(b.Content,"问问她"));
            ask.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(FindChild<TextBlock>(root,t=>t.Text.Contains("12.5°C") && t.Text.Contains("体感") && t.Text.Contains("雨"))!=null,
                "Weather view supports adding a city, refreshing a forecast and a weather-aware character reply");
            Snapshot(studio,"weather-card",snapshots);
            FindChild<Button>(root,b=>Equals(b.Content,"移除此地点")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Expect(app.State.WeatherPlaces.Count==0 && FindChild<TextBlock>(root,t=>t.Text=="尚未添加地点")!=null,
                "Weather page can return to the empty state via its remove button");
        }
    }
}
