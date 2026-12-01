using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Lunaria
{
    public class WeatherDay
    {
        public string Date;
        public int Code;
        public double Low, High;
    }

    public class WeatherReport
    {
        public string LocalTime;
        public long FetchedUtc;
        public int Code, Humidity;
        public bool Daylight;
        public double Temperature, Feels, Wind;
        public List<WeatherDay> Days = new List<WeatherDay>();
        internal bool Fresh { get { long age = DateTime.UtcNow.Ticks - FetchedUtc; return age >= 0 && age < TimeSpan.FromMinutes(30).Ticks; } }
    }

    public class WeatherPlace
    {
        public string Id, Name, Region;
        public double Latitude, Longitude;
        public WeatherReport Report;

        internal bool Valid { get { return !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(Name) &&
            Latitude >= -90 && Latitude <= 90 && Longitude >= -180 && Longitude <= 180; } }
    }

    public partial class PetState
    {
        public List<WeatherPlace> WeatherPlaces = new List<WeatherPlace>();
        public string WeatherPlaceId = "";

        internal void NormalizeWeather()
        {
            if (WeatherPlaces == null) WeatherPlaces = new List<WeatherPlace>();
            var seen = new HashSet<string>();
            WeatherPlaces.RemoveAll(p => p == null || !p.Valid || !seen.Add(p.Id));
            foreach (var p in WeatherPlaces) {
                var report = p.Report;
                DateTime observation;
                if (report != null && (report.Days == null || report.Days.Any(d => d == null) ||
                    !WeatherFeed.LocalTime(report.LocalTime, out observation))) p.Report = null;
            }
            if (!seen.Contains(WeatherPlaceId)) WeatherPlaceId = WeatherPlaces.Count == 0 ? "" : WeatherPlaces[0].Id;
        }
    }

    internal static class WeatherFeed
    {
        static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(14), MaxResponseContentBufferSize = 256 * 1024 };
        internal static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        internal static bool LocalTime(string value, out DateTime time)
        {
            return DateTime.TryParseExact(value,"yyyy-MM-dd'T'HH:mm",Invariant,DateTimeStyles.None,out time);
        }
        internal static string Summary(int code)
        {
            switch (code) {
                case 0: return "晴"; case 1: return "大部晴朗"; case 2: return "多云"; case 3: return "阴";
                case 45: case 48: return "雾";
                case 51: case 53: case 55: return "细雨"; case 56: case 57: case 66: case 67: return "冻雨";
                case 61: return "小雨"; case 63: return "中雨"; case 65: return "大雨";
                case 71: return "小雪"; case 73: return "中雪"; case 75: return "大雪"; case 77: return "米雪";
                case 80: case 81: case 82: return "阵雨"; case 85: case 86: return "阵雪";
                case 95: return "雷雨"; case 96: case 99: return "雷雨伴冰雹"; default: return "天气待确认";
            }
        }
        internal static string Scene(WeatherReport r)
        {
            if (r == null) return "day";
            if ((r.Code >= 71 && r.Code <= 77) || r.Code == 85 || r.Code == 86) return "snow";
            if (r.Code >= 45) return "rain";
            return r.Daylight ? "day" : "night";
        }
        internal static string Degrees(double n) { return n.ToString("0.#",Invariant) + "°"; }

        internal sealed class GeoResponse { public Location[] results {get;set;} }
        internal sealed class Location {
            public long id {get;set;}
            public string name {get;set;} public string admin1 {get;set;} public string admin2 {get;set;} public string country {get;set;}
            public double? latitude {get;set;} public double? longitude {get;set;}
        }
        internal sealed class Forecast { public Current current {get;set;} public Daily daily {get;set;} }
        internal sealed class Current {
            public string time {get;set;} public double? temperature_2m {get;set;} public double? apparent_temperature {get;set;}
            public int? relative_humidity_2m {get;set;} public int? weather_code {get;set;} public int? is_day {get;set;} public double? wind_speed_10m {get;set;}
        }
        internal sealed class Daily {
            public string[] time {get;set;} public double?[] temperature_2m_min {get;set;} public double?[] temperature_2m_max {get;set;} public int?[] weather_code {get;set;}
        }

        internal static List<WeatherPlace> ParsePlaces(string json)
        {
            var geo = new JavaScriptSerializer().Deserialize<GeoResponse>(json);
            var places = new List<WeatherPlace>();
            foreach (var row in geo == null || geo.results == null ? new Location[0] : geo.results) {
                if (row == null || row.id <= 0 || !row.latitude.HasValue || !row.longitude.HasValue) continue;
                var place = new WeatherPlace { Id = row.id.ToString(Invariant), Name = row.name, Latitude = row.latitude.Value,
                    Longitude = row.longitude.Value, Region = string.Join(" · ",new[] {row.admin2,row.admin1,row.country}.Where(s => !string.IsNullOrWhiteSpace(s) && s != row.name).Distinct()) };
                if (place.Valid && places.All(p => p.Id != place.Id)) places.Add(place);
            }
            return places;
        }

        internal static Task<string> Get(string url) { return client.GetStringAsync(url); }
        internal static async Task<List<WeatherPlace>> Search(string term)
        {
            term = term.Trim().Replace('，',',');
            string[] coords = term.Split(',');
            double lat, lon;
            if (coords.Length == 2 && double.TryParse(coords[0], NumberStyles.Float,Invariant,out lat) &&
                double.TryParse(coords[1], NumberStyles.Float,Invariant,out lon)) {
                string pair = lat.ToString("0.####",Invariant) + ", " + lon.ToString("0.####",Invariant);
                var place = new WeatherPlace { Id = "geo:" + pair, Name = pair, Region = "自选坐标", Latitude = lat, Longitude = lon };
                return place.Valid ? new List<WeatherPlace>{place} : new List<WeatherPlace>();
            }
            var result = ParsePlaces(await Get("https://geocoding-api.open-meteo.com/v1/search?count=10&language=zh&name=" + Uri.EscapeDataString(term)));
            if (result.Count == 0 && term.Length > 2 && "市县区".Contains(term[term.Length-1]))
                result = ParsePlaces(await Get("https://geocoding-api.open-meteo.com/v1/search?count=10&language=zh&name=" + Uri.EscapeDataString(term.Substring(0,term.Length-1))));
            return result;
        }

        internal static string ForecastUrl(WeatherPlace p)
        {
            return "https://api.open-meteo.com/v1/forecast?latitude=" + p.Latitude.ToString("0.####",Invariant) +
                "&longitude=" + p.Longitude.ToString("0.####",Invariant) +
                "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,is_day,wind_speed_10m" +
                "&daily=weather_code,temperature_2m_max,temperature_2m_min&forecast_days=3&timezone=auto";
        }

        internal static WeatherReport ParseForecast(string json)
        {
            var result = new JavaScriptSerializer().Deserialize<Forecast>(json);
            var c = result == null ? null : result.current;
            DateTime observed;
            if (c == null || !LocalTime(c.time,out observed) || !c.temperature_2m.HasValue || !c.apparent_temperature.HasValue ||
                !c.wind_speed_10m.HasValue || !c.relative_humidity_2m.HasValue || !c.weather_code.HasValue || !c.is_day.HasValue)
                throw new FormatException("天气服务暂未提供完整的当前数据。");
            var report = new WeatherReport { LocalTime = c.time, FetchedUtc = DateTime.UtcNow.Ticks, Temperature = c.temperature_2m.Value,
                Feels = c.apparent_temperature.Value, Wind = c.wind_speed_10m.Value, Humidity = c.relative_humidity_2m.Value,
                Code = c.weather_code.Value, Daylight = c.is_day.Value == 1 };
            var d = result.daily;
            if (d != null && d.time != null && d.temperature_2m_min != null && d.temperature_2m_max != null && d.weather_code != null) {
                int count = new[]{3,d.time.Length,d.temperature_2m_max.Length,d.temperature_2m_min.Length,d.weather_code.Length}.Min();
                for (int i=0; i<count; i++) {
                    DateTime date;
                    if (DateTime.TryParseExact(d.time[i],"yyyy-MM-dd",Invariant,DateTimeStyles.None,out date) && d.temperature_2m_min[i].HasValue &&
                        d.temperature_2m_max[i].HasValue && d.weather_code[i].HasValue)
                        report.Days.Add(new WeatherDay {Date=d.time[i],Low=d.temperature_2m_min[i].Value,High=d.temperature_2m_max[i].Value,Code=d.weather_code[i].Value});
                }
            }
            return report;
        }
    }

    public sealed partial class Companion
    {
        readonly HashSet<WeatherPlace> fetchingWeather = new HashSet<WeatherPlace>();
        readonly Dictionary<WeatherPlace,DateTime> weatherRetry = new Dictionary<WeatherPlace,DateTime>();
        internal Func<string, Task<string>> FetchForecast = WeatherFeed.Get;
        internal int WeatherRevision {get; private set;}
        internal WeatherPlace CurrentPlace { get { return State.WeatherPlaces.Find(p => p.Id == State.WeatherPlaceId); } }
        internal string WeatherSummary {
            get {
                var p = CurrentPlace;
                if (p == null) return "添加你想看的地点";
                var r = p.Report;
                if (r == null) return p.Name + (weatherRetry.ContainsKey(p) ? " · 暂无法更新" : " · 等待天气");
                return p.Name + " · " + WeatherFeed.Summary(r.Code) + "  " + WeatherFeed.Degrees(r.Temperature) + "C" +
                    (r.Fresh && !weatherRetry.ContainsKey(p) ? "" : "（上次数据）");
            }
        }
        internal void SelectWeather(WeatherPlace place)
        {
            if (place == null || !place.Valid) return;
            if (!State.WeatherPlaces.Any(p => p.Id == place.Id)) State.WeatherPlaces.Add(place);
            State.WeatherPlaceId = place.Id; WeatherRevision++; Save();
        }
        internal void RemoveWeather(WeatherPlace place)
        {
            if (!State.WeatherPlaces.Remove(place)) return;
            weatherRetry.Remove(place);
            State.NormalizeWeather(); WeatherRevision++; Save();
        }
        internal bool WeatherBusy(WeatherPlace p) { return p != null && fetchingWeather.Contains(p); }
        internal bool WeatherFailed(WeatherPlace p) { return p != null && weatherRetry.ContainsKey(p); }
        internal async void AutoRefreshWeather() { await RefreshWeather(false); }
        internal async Task RefreshWeather(bool manual)
        {
            var p = CurrentPlace;
            if (p == null || WeatherBusy(p)) return;
            DateTime retry;
            if (!manual && ((p.Report != null && p.Report.Fresh) || (weatherRetry.TryGetValue(p,out retry) && retry > DateTime.UtcNow))) return;
            fetchingWeather.Add(p); WeatherRevision++;
            try {
                var report = WeatherFeed.ParseForecast(await FetchForecast(WeatherFeed.ForecastUrl(p)));
                if (!quitting && State.WeatherPlaces.Contains(p)) { p.Report = report; weatherRetry.Remove(p); Save(); }
            } catch (Exception e) {
                if (!WeatherError(e)) throw;
                if (State.WeatherPlaces.Contains(p)) weatherRetry[p] = DateTime.UtcNow.AddMinutes(5);
            } finally { fetchingWeather.Remove(p); WeatherRevision++; }
        }
        internal static bool WeatherError(Exception e)
        {
            return e is TaskCanceledException || e is HttpRequestException || e is FormatException ||
                e is ArgumentException || e is InvalidOperationException || e is OverflowException;
        }
    }
}
