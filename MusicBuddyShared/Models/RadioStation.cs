namespace MusicBuddyShared.Models;

public class RadioStation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public string? HomepageUrl { get; set; }
    public string? FaviconUrl { get; set; }
    public string? Tags { get; set; }
    public string? CountryCode { get; set; }
    public string? StationUuid { get; set; } // radio-browser.info stationuuid, for click reporting
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}