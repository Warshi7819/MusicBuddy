using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MusicBuddyAPI.Services;
using MusicBuddyShared.Dtos;

namespace MusicBuddyAPI.Controllers;

[ApiController]
[Route("api/radio")]
[Authorize]
public class RadioController : ControllerBase
{
    private readonly RadioBrowserService _radioBrowser;

    public RadioController(RadioBrowserService radioBrowser) => _radioBrowser = radioBrowser;

    [HttpGet("search")]
    public async Task<ActionResult<List<RadioBrowserStationDto>>> Search(
        [FromQuery] string? name,
        [FromQuery] string? countrycode,
        [FromQuery] string? tag,
        [FromQuery] string order = "clickcount",
        [FromQuery] int page = 1,
        [FromQuery] int limit = 24,
        [FromQuery] bool includeHttp = false,
        CancellationToken ct = default)
    {
        try
        {
            return await _radioBrowser.SearchAsync(name, countrycode, tag, order, page, limit, includeHttp, ct);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = "radio-browser.info is unreachable", detail = ex.Message });
        }
    }

    [HttpGet("countries")]
    public async Task<ActionResult<List<RadioCountryDto>>> Countries(CancellationToken ct = default)
    {
        try
        {
            return await _radioBrowser.GetCountryCodesAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = "radio-browser.info is unreachable", detail = ex.Message });
        }
    }

    [HttpGet("tags")]
    public async Task<ActionResult<List<RadioTagDto>>> Tags(CancellationToken ct = default)
    {
        try
        {
            return await _radioBrowser.GetTagsAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(502, new { message = "radio-browser.info is unreachable", detail = ex.Message });
        }
    }

    [HttpPost("click/{stationUuid}")]
    public async Task<IActionResult> Click(string stationUuid, CancellationToken ct = default)
    {
        await _radioBrowser.ReportClickAsync(stationUuid, ct);
        return NoContent();
    }
}
