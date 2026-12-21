using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MusicBuddyShared.Dtos;
using MusicBuddyShared.Models;

namespace MusicBuddyWeb.Pages;

public class RadioModel : PageModel
{
    private readonly IHttpClientFactory _http;
    private readonly ILogger<RadioModel> _logger;

    public RadioModel(IHttpClientFactory http, ILogger<RadioModel> logger)
    {
        _http = http;
        _logger = logger;
    }

    public void OnGet()
    {
    }

    // --- Saved stations (proxied to MusicBuddyAPI) ---

    public async Task<IActionResult> OnGetStationsAsync()
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var stations = await client.GetFromJsonAsync<List<RadioStation>>("/api/radiostations");
            return new JsonResult(stations ?? new List<RadioStation>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading radio stations");
            return StatusCode(500, new { message = "Error loading radio stations" });
        }
    }

    public async Task<IActionResult> OnPostSaveAsync([FromBody] RadioStationRequest request)
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var response = await client.PostAsJsonAsync("/api/radiostations", request);
            if (!response.IsSuccessStatusCode)
                return StatusCode((int)response.StatusCode, new { message = "Could not save station" });

            var station = await response.Content.ReadFromJsonAsync<RadioStation>();
            return new JsonResult(station);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving radio station");
            return StatusCode(500, new { message = "Error saving station" });
        }
    }

    public async Task<IActionResult> OnPostUpdateAsync(int id, [FromBody] RadioStationRequest request)
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var response = await client.PutAsJsonAsync($"/api/radiostations/{id}", request);
            if (!response.IsSuccessStatusCode)
                return StatusCode((int)response.StatusCode, new { message = "Could not update station" });
            return new NoContentResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating radio station");
            return StatusCode(500, new { message = "Error updating station" });
        }
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var response = await client.DeleteAsync($"/api/radiostations/{id}");
            if (!response.IsSuccessStatusCode)
                return StatusCode((int)response.StatusCode, new { message = "Could not delete station" });
            return new NoContentResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting radio station");
            return StatusCode(500, new { message = "Error deleting station" });
        }
    }

    // --- radio-browser.info browse (proxied) ---

    public async Task<IActionResult> OnGetSearchAsync(
        string? name, string? countrycode, string? tag, string order = "clickcount", int page = 1, bool includeHttp = false)
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var url = $"/api/radio/search?order={Uri.EscapeDataString(order)}&page={page}&limit=24&includeHttp={includeHttp.ToString().ToLowerInvariant()}";
            if (!string.IsNullOrWhiteSpace(name)) url += "&name=" + Uri.EscapeDataString(name);
            if (!string.IsNullOrWhiteSpace(countrycode)) url += "&countrycode=" + Uri.EscapeDataString(countrycode);
            if (!string.IsNullOrWhiteSpace(tag)) url += "&tag=" + Uri.EscapeDataString(tag);

            var stations = await client.GetFromJsonAsync<List<RadioBrowserStationDto>>(url);
            return new JsonResult(stations ?? new List<RadioBrowserStationDto>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching radio stations");
            return StatusCode(502, new { message = "radio-browser.info is unreachable" });
        }
    }

    public async Task<IActionResult> OnGetCountriesAsync()
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var countries = await client.GetFromJsonAsync<List<RadioCountryDto>>("/api/radio/countries");
            return new JsonResult(countries ?? new List<RadioCountryDto>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading radio countries");
            return StatusCode(502, new { message = "radio-browser.info is unreachable" });
        }
    }

    public async Task<IActionResult> OnGetTagsAsync()
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            var tags = await client.GetFromJsonAsync<List<RadioTagDto>>("/api/radio/tags");
            return new JsonResult(tags ?? new List<RadioTagDto>());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading radio tags");
            return StatusCode(502, new { message = "radio-browser.info is unreachable" });
        }
    }

    public async Task<IActionResult> OnPostClickAsync([FromBody] RadioClickRequest request)
    {
        var client = _http.CreateClient("MusicBuddyAPI");
        try
        {
            await client.PostAsync($"/api/radio/click/{Uri.EscapeDataString(request.StationUuid)}", null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error reporting radio click");
        }
        return new NoContentResult();
    }
}

public class RadioStationRequest
{
    public string Name { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public string? HomepageUrl { get; set; }
    public string? FaviconUrl { get; set; }
    public string? Tags { get; set; }
    public string? CountryCode { get; set; }
    public string? StationUuid { get; set; }
}

public class RadioClickRequest
{
    public string StationUuid { get; set; } = string.Empty;
}
