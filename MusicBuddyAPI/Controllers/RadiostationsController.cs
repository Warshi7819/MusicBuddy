using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusicBuddyAPI.Data;
using MusicBuddyShared.Models;

namespace MusicBuddyAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RadiostationsController : ControllerBase
{
    private readonly MusicBuddyDbContext _db;

    public RadiostationsController(MusicBuddyDbContext db) => _db = db;

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<ActionResult<List<RadioStation>>> GetAll()
    {
        return await _db.RadioStations
            .Where(r => r.UserId == CurrentUserId)
            .OrderBy(r => r.SortOrder)
            .ThenBy(r => r.Name)
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<RadioStation>> Create(RadioStationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });
        if (!TryValidateStreamUrl(request.StreamUrl, out var streamUrl, out var error))
            return BadRequest(new { message = error });

        var maxOrder = await _db.RadioStations
            .Where(r => r.UserId == CurrentUserId)
            .MaxAsync(r => (int?)r.SortOrder) ?? 0;

        var station = new RadioStation
        {
            UserId = CurrentUserId,
            Name = request.Name.Trim(),
            StreamUrl = streamUrl,
            HomepageUrl = NormalizeUrl(request.HomepageUrl),
            FaviconUrl = NormalizeUrl(request.FaviconUrl),
            Tags = NormalizeTags(request.Tags),
            CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? null : request.CountryCode.Trim().ToUpperInvariant(),
            StationUuid = string.IsNullOrWhiteSpace(request.StationUuid) ? null : request.StationUuid.Trim(),
            SortOrder = maxOrder + 1,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.RadioStations.Add(station);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetAll), new { id = station.Id }, station);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, RadioStationRequest request)
    {
        var station = await _db.RadioStations
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);
        if (station is null) return NotFound();

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });
        if (!TryValidateStreamUrl(request.StreamUrl, out var streamUrl, out var error))
            return BadRequest(new { message = error });

        station.Name = request.Name.Trim();
        station.StreamUrl = streamUrl;
        station.HomepageUrl = NormalizeUrl(request.HomepageUrl);
        station.FaviconUrl = NormalizeUrl(request.FaviconUrl);
        station.Tags = NormalizeTags(request.Tags);
        station.CountryCode = string.IsNullOrWhiteSpace(request.CountryCode) ? null : request.CountryCode.Trim().ToUpperInvariant();
        station.StationUuid = string.IsNullOrWhiteSpace(request.StationUuid) ? null : request.StationUuid.Trim();
        station.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var station = await _db.RadioStations
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == CurrentUserId);
        if (station is null) return NotFound();

        _db.RadioStations.Remove(station);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static bool TryValidateStreamUrl(string? url, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(url))
        {
            error = "Stream URL is required";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Stream URL must be a valid http(s) URL";
            return false;
        }

        normalized = uri.ToString();
        return true;
    }

    private static string? NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) ? uri.ToString() : null;
    }

    private static string? NormalizeTags(string? tags)
    {
        if (string.IsNullOrWhiteSpace(tags)) return null;
        var parts = tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => t.ToLowerInvariant())
            .Distinct();
        return string.Join(',', parts);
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
