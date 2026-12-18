using System.Net.Http;
using System.Text.Json;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.Services;

public sealed class WeatherService
{
    private readonly IStorageRepository _repository;
    private readonly ISettingsService _settings;
    private readonly HttpClient _httpClient;

    public WeatherService(IStorageRepository repository, ISettingsService settings, HttpClient? httpClient = null)
    {
        _repository = repository;
        _settings = settings;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<(WeatherSnapshot? Snapshot, string? StatusMessage)> GetWeatherAsync(string locationName, CancellationToken ct = default)
    {
        var query = string.IsNullOrWhiteSpace(locationName) ? "Bengaluru" : locationName.Trim();
        try
        {
            var geoUrl = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(query)}&count=1&language=en&format=json";
            using var geoResp = await _httpClient.GetAsync(geoUrl, ct);
            geoResp.EnsureSuccessStatusCode();
            using var geoDoc = JsonDocument.Parse(await geoResp.Content.ReadAsStringAsync(ct));

            if (!geoDoc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
            {
                var cachedNotFound = await _repository.GetCachedWeatherAsync(query);
                return (cachedNotFound, $"Location '{query}' not found.");
            }

            var first = results[0];
            double lat = first.GetProperty("latitude").GetDouble();
            double lon = first.GetProperty("longitude").GetDouble();
            string resolvedName = first.GetProperty("name").GetString() ?? query;

            var baseUrl = string.IsNullOrWhiteSpace(_settings.Current.WeatherProviderUrl)
                ? "https://api.open-meteo.com/v1/forecast"
                : _settings.Current.WeatherProviderUrl.Trim();

            var url = $"{baseUrl}?latitude={lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                      $"&longitude={lon.ToString(System.Globalization.CultureInfo.InvariantCulture)}" +
                      $"&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m" +
                      $"&hourly=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,uv_index_max" +
                      $"&timezone=auto&forecast_days=7";

            if (!string.IsNullOrWhiteSpace(_settings.Current.WeatherApiKey))
            {
                url += $"&apikey={Uri.EscapeDataString(_settings.Current.WeatherApiKey)}";
            }

            using var wxResp = await _httpClient.GetAsync(url, ct);
            wxResp.EnsureSuccessStatusCode();
            using var wxDoc = JsonDocument.Parse(await wxResp.Content.ReadAsStringAsync(ct));
            var root = wxDoc.RootElement;
            var cur = root.GetProperty("current");
            int curCode = cur.GetProperty("weather_code").GetInt32();

            var snap = new WeatherSnapshot
            {
                LocationName = resolvedName,
                Latitude = lat,
                Longitude = lon,
                TemperatureC = cur.GetProperty("temperature_2m").GetDouble(),
                ApparentTemperatureC = cur.GetProperty("apparent_temperature").GetDouble(),
                HumidityPercent = cur.GetProperty("relative_humidity_2m").GetDouble(),
                WindSpeedKmh = cur.GetProperty("wind_speed_10m").GetDouble(),
                WeatherCode = curCode,
                ConditionLabel = MapWeatherCode(curCode),
                IsCached = false,
                UpdatedAtUtc = DateTime.UtcNow
            };

            if (root.TryGetProperty("hourly", out var hourly))
            {
                var times = hourly.GetProperty("time");
                var temps = hourly.GetProperty("temperature_2m");
                var codes = hourly.GetProperty("weather_code");
                int count = Math.Min(12, times.GetArrayLength());
                for (int i = 0; i < count; i++)
                {
                    int code = codes[i].GetInt32();
                    snap.Hourly.Add(new WeatherHourlyPoint
                    {
                        TimeLocal = DateTime.Parse(times[i].GetString()!),
                        TemperatureC = temps[i].GetDouble(),
                        WeatherCode = code,
                        Condition = MapWeatherCode(code)
                    });
                }
            }

            if (root.TryGetProperty("daily", out var daily))
            {
                var times = daily.GetProperty("time");
                var maxT = daily.GetProperty("temperature_2m_max");
                var minT = daily.GetProperty("temperature_2m_min");
                var codes = daily.GetProperty("weather_code");
                var uvs = daily.GetProperty("uv_index_max");
                if (uvs.GetArrayLength() > 0) snap.UvIndex = uvs[0].GetDouble();

                int count = Math.Min(7, times.GetArrayLength());
                for (int i = 0; i < count; i++)
                {
                    int code = codes[i].GetInt32();
                    snap.Daily.Add(new WeatherDailyPoint
                    {
                        DateLocal = DateTime.Parse(times[i].GetString()!),
                        MaxTempC = maxT[i].GetDouble(),
                        MinTempC = minT[i].GetDouble(),
                        WeatherCode = code,
                        Condition = MapWeatherCode(code)
                    });
                }
            }

            await _repository.SaveCachedWeatherAsync(query, snap);
            return (snap, null);
        }
        catch (Exception ex)
        {
            var cached = await _repository.GetCachedWeatherAsync(query);
            if (cached != null)
            {
                cached.IsCached = true;
                return (cached, $"Offline or provider error ({ex.Message}). Showing cached weather.");
            }
            return (null, $"Unable to fetch weather: {ex.Message}");
        }
    }

    public static string MapWeatherCode(int code) => code switch
    {
        0 => "Clear Sky",
        1 or 2 => "Partly Cloudy",
        3 => "Overcast",
        45 or 48 => "Foggy",
        51 or 53 or 55 => "Drizzle",
        61 or 63 or 65 => "Rain",
        71 or 73 or 75 => "Snow",
        80 or 81 or 82 => "Rain Showers",
        95 or 96 or 99 => "Thunderstorm",
        _ => "Variable"
    };
}
