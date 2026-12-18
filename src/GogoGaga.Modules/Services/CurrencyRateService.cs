using System.Net.Http;
using System.Text.Json;
using GogoGaga.Core.Interfaces;
using GogoGaga.Domain.Models;

namespace GogoGaga.Modules.Services;

public sealed class CurrencyRateService
{
    private readonly IStorageRepository _repository;
    private readonly HttpClient _httpClient;

    private static readonly Dictionary<string, double> FallbackSeedRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = 1.0,
        ["EUR"] = 0.92,
        ["GBP"] = 0.79,
        ["INR"] = 84.0,
        ["JPY"] = 152.0,
        ["AUD"] = 1.53,
        ["CAD"] = 1.39,
        ["CHF"] = 0.88,
        ["CNY"] = 7.24,
        ["SGD"] = 1.34
    };

    public CurrencyRateService(IStorageRepository repository, HttpClient? httpClient = null)
    {
        _repository = repository;
        _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    public async Task<CachedExchangeRates> GetRatesAsync(bool forceRefresh = false, CancellationToken ct = default)
    {
        if (!forceRefresh)
        {
            var existing = await _repository.GetCachedExchangeRatesAsync();
            if (existing != null && (DateTime.UtcNow - existing.FetchedAtUtc) < TimeSpan.FromHours(1))
            {
                return existing;
            }
        }

        try
        {
            using var resp = await _httpClient.GetAsync("https://open.er-api.com/v6/latest/USD", ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));

            var ratesDict = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("rates", out var ratesEl))
            {
                foreach (var prop in ratesEl.EnumerateObject())
                {
                    if (prop.Value.TryGetDouble(out var v) && v > 0)
                        ratesDict[prop.Name] = v;
                }
            }

            if (ratesDict.Count > 0)
            {
                var live = new CachedExchangeRates
                {
                    BaseCurrency = "USD",
                    Rates = ratesDict,
                    FetchedAtUtc = DateTime.UtcNow,
                    IsLive = true
                };
                await _repository.SaveCachedExchangeRatesAsync(live);
                live.IsLive = true;
                return live;
            }
        }
        catch
        {
            // Fallback to cached rates below
        }

        var cached = await _repository.GetCachedExchangeRatesAsync();
        if (cached != null)
        {
            cached.IsLive = false;
            return cached;
        }

        return new CachedExchangeRates
        {
            BaseCurrency = "USD",
            Rates = new Dictionary<string, double>(FallbackSeedRates, StringComparer.OrdinalIgnoreCase),
            FetchedAtUtc = DateTime.UtcNow,
            IsLive = false
        };
    }
}
