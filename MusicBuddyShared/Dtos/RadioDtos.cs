namespace MusicBuddyShared.Dtos;

public class RadioBrowserStationDto
{
    public string StationUuid { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string UrlResolved { get; set; } = string.Empty;
    public string? Homepage { get; set; }
    public string? Favicon { get; set; }
    public string Tags { get; set; } = string.Empty;
    public string? Country { get; set; }
    public string? CountryCode { get; set; }
    public string? Language { get; set; }
    public string? Codec { get; set; }
    public int Bitrate { get; set; }
    public bool Hls { get; set; }
    public int Votes { get; set; }
    public int ClickCount { get; set; }
    public int ClickTrend { get; set; }
    public bool LastCheckOk { get; set; }
    public bool IsHttps => UrlResolved.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                        || Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

public class RadioCountryDto
{
    public string Code { get; set; } = string.Empty;
    public int StationCount { get; set; }
}

public class RadioTagDto
{
    public string Name { get; set; } = string.Empty;
    public int StationCount { get; set; }
}
