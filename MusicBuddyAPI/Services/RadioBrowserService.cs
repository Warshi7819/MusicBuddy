using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using MusicBuddyShared.Dtos;

namespace MusicBuddyAPI.Services;

/// <summary>
/// Client for the community radio-browser.info station index.
/// Uses the public mirror pool with fallbacks and short-lived caching.
/// </summary>
public class RadioBrowserService
{
    private static readonly string[] Hosts =
    {
        "https://all.api.radio-browser.info",
        "https://de1.api.radio-browser.info",
        "https://fi1.api.radio-browser.info",
        "https://nl1.api.radio-browser.info"
    };

    private static readonly HashSet<string> AllowedOrders = new()
    {
        "clickcount", "clicktrend", "votes", "name", "random"
    };

    private readonly IHttpClientFactory _httpFactory;
    private readonly IMemoryCache _cache;

    public RadioBrowserService(IHttpClientFactory httpFactory, IMemoryCache cache)
    {
        _httpFactory = httpFactory;
        _cache = cache;
    }

    public async Task<List<RadioBrowserStationDto>> SearchAsync(
        string? name, string? countryCode, string? tag, string order, int page, int limit, bool includeHttp, CancellationToken ct)
    {
        if (!AllowedOrders.Contains(order)) order = "clickcount";
        page = Math.Max(1, page);
        limit = Math.Clamp(limit, 1, 100);

        // HLS streams cannot play in most browsers without extra libraries, so filter
        // them out. Over-fetch a little to compensate for the removed rows.
        var fetchLimit = Math.Min(limit * 2, 200);
        var offset = (page - 1) * limit;

        var query = new List<string>
        {
            "hidebroken=true",
            $"order={order}",
            $"reverse={(order == "name" ? "false" : "true")}",
            $"limit={fetchLimit}",
            $"offset={offset}"
        };
        if (!string.IsNullOrWhiteSpace(name)) query.Add("name=" + Uri.EscapeDataString(name.Trim()));
        if (!string.IsNullOrWhiteSpace(countryCode)) query.Add("countrycode=" + Uri.EscapeDataString(countryCode.Trim().ToUpperInvariant()));
        if (!string.IsNullOrWhiteSpace(tag)) query.Add("tagList=" + Uri.EscapeDataString(tag.Trim().ToLowerInvariant()));
        if (!includeHttp) query.Add("is_https=true");

        var path = "/json/stations/search?" + string.Join("&", query);
        var cacheKey = "radio:search:" + path;
        if (_cache.TryGetValue(cacheKey, out List<RadioBrowserStationDto>? cached) && cached is not null)
            return cached;

        var wire = await GetJsonAsync<List<WireStation>>(path, ct) ?? new();
        var result = wire
            .Where(s => s.Hls != 1)
            .Select(Map)
            .Take(limit)
            .ToList();

        _cache.Set(cacheKey, result, TimeSpan.FromMinutes(10));
        return result;
    }

    public async Task<List<RadioCountryDto>> GetCountryCodesAsync(CancellationToken ct)
    {
        const string cacheKey = "radio:countrycodes";
        if (_cache.TryGetValue(cacheKey, out List<RadioCountryDto>? cached) && cached is not null)
            return cached;

        var wire = await GetJsonAsync<List<WireCountry>>("/json/countrycodes?order=stationcount&reverse=true&limit=250", ct) ?? new();
        var result = wire
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .Select(c => new RadioCountryDto { Code = (c.Name ?? string.Empty).Trim().ToUpperInvariant(), StationCount = c.StationCount })
            .ToList();

        _cache.Set(cacheKey, result, TimeSpan.FromHours(6));
        return result;
    }

    public async Task<List<RadioTagDto>> GetTagsAsync(CancellationToken ct)
    {
        const string cacheKey = "radio:tags";
        if (_cache.TryGetValue(cacheKey, out List<RadioTagDto>? cached) && cached is not null)
            return cached;

        var wire = await GetJsonAsync<List<WireTag>>("/json/tags/list?order=stationcount&reverse=true&limit=100", ct) ?? new();
        var result = wire
            .Where(t => !string.IsNullOrWhiteSpace(t.Name))
            .Select(t => new RadioTagDto { Name = (t.Name ?? string.Empty).Trim().ToLowerInvariant(), StationCount = t.StationCount })
            .OrderByDescending(t => t.StationCount)
            .ToList();

        _cache.Set(cacheKey, result, TimeSpan.FromHours(6));
        return result;
    }

    /// <summary>Reports a playback click so the popularity metrics stay meaningful. Never throws.</summary>
    public async Task ReportClickAsync(string stationUuid, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(stationUuid)) return;
        try
        {
            await GetJsonAsync<JsonElement>("/json/url/" + Uri.EscapeDataString(stationUuid.Trim()), ct);
        }
        catch
        {
            // Click reporting is best-effort; ignore failures.
        }
    }

    private async Task<T?> GetJsonAsync<T>(string path, CancellationToken ct)
    {
        var client = _httpFactory.CreateClient("RadioBrowser");
        Exception? last = null;

        foreach (var host in Hosts)
        {
            try
            {
                using var response = await client.GetAsync(host + path, ct);
                if (!response.IsSuccessStatusCode) { last = new HttpRequestException($"{host} returned {(int)response.StatusCode}"); continue; }

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                last = ex;
            }
        }

        throw last ?? new HttpRequestException("No radio-browser server reachable");
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static RadioBrowserStationDto Map(WireStation s) => new()
    {
        StationUuid = s.StationUuid ?? string.Empty,
        Name = s.Name ?? string.Empty,
        Url = s.Url ?? string.Empty,
        UrlResolved = s.UrlResolved ?? s.Url ?? string.Empty,
        Homepage = s.Homepage,
        Favicon = s.Favicon,
        Tags = s.Tags ?? string.Empty,
        Country = s.Country,
        CountryCode = s.CountryCode,
        Language = s.Language,
        Codec = s.Codec,
        Bitrate = s.Bitrate,
        Hls = s.Hls == 1,
        Votes = s.Votes,
        ClickCount = s.ClickCount,
        ClickTrend = s.ClickTrend,
        LastCheckOk = s.LastCheckOk == 1
    };

    private class WireStation
    {
        [JsonPropertyName("stationuuid")] public string? StationUuid { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("url_resolved")] public string? UrlResolved { get; set; }
        [JsonPropertyName("homepage")] public string? Homepage { get; set; }
        [JsonPropertyName("favicon")] public string? Favicon { get; set; }
        [JsonPropertyName("tags")] public string? Tags { get; set; }
        [JsonPropertyName("country")] public string? Country { get; set; }
        [JsonPropertyName("countrycode")] public string? CountryCode { get; set; }
        [JsonPropertyName("language")] public string? Language { get; set; }
        [JsonPropertyName("codec")] public string? Codec { get; set; }
        [JsonPropertyName("bitrate")] public int Bitrate { get; set; }
        [JsonPropertyName("hls")] public int Hls { get; set; }
        [JsonPropertyName("votes")] public int Votes { get; set; }
        [JsonPropertyName("clickcount")] public int ClickCount { get; set; }
        [JsonPropertyName("clicktrend")] public int ClickTrend { get; set; }
        [JsonPropertyName("lastcheckok")] public int LastCheckOk { get; set; }
    }

    private class WireCountry
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("stationcount")] public int StationCount { get; set; }
    }

    private class WireTag
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("stationcount")] public int StationCount { get; set; }
    }
}
