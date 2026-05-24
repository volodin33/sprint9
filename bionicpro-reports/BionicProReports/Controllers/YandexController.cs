using BionicProReports.Models;
using BionicProReports.Services;
using Microsoft.AspNetCore.Mvc;

namespace BionicProReports.Controllers;

[ApiController]
[Route("yandex")]
public class YandexController : ControllerBase
{
    private readonly YandexProfileService _profileService;
    private readonly ILogger<YandexController> _logger;

    public YandexController(YandexProfileService profileService, ILogger<YandexController> logger)
    {
        _profileService = profileService;
        _logger = logger;
    }

    [HttpPost("profile")]
    public async Task<IActionResult> UpsertProfile([FromBody] Dictionary<string, string> body)
    {
        if (!body.TryGetValue("yandex_id", out var yandexId) || string.IsNullOrEmpty(yandexId))
            return BadRequest(new { error = "yandex_id is required" });

        var req = new YandexProfileRequest
        {
            YandexId = yandexId,
            Email = body.GetValueOrDefault("email", ""),
            RealName = body.GetValueOrDefault("real_name", ""),
            Login = body.GetValueOrDefault("login", ""),
        };

        await _profileService.UpsertAsync(req);
        return Ok(new { status = "ok", yandex_id = req.YandexId });
    }

    [HttpGet("profile/{yandexId}")]
    public async Task<IActionResult> GetProfile(string yandexId)
    {
        var profile = await _profileService.GetAsync(yandexId);
        if (profile == null)
            return NotFound(new { error = "profile not found" });
        return Ok(profile);
    }
}
