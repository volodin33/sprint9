using System.Text.Json;
using BionicProReports.Models;
using BionicProReports.Services;
using Microsoft.AspNetCore.Mvc;

namespace BionicProReports.Controllers;

[ApiController]
[Route("reports")]
public class ReportsController : ControllerBase
{
    private readonly ClickHouseService _clickhouse;
    private readonly AuthService _authService;
    private readonly IS3Service _s3;
    private readonly CdnService _cdn;
    private readonly ILogger<ReportsController> _logger;

    private const string SessionHeader = "X-Session-Id";

    private static readonly JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public ReportsController(
        ClickHouseService clickhouse,
        AuthService authService,
        IS3Service s3,
        CdnService cdn,
        ILogger<ReportsController> logger)
    {
        _clickhouse = clickhouse;
        _authService = authService;
        _s3 = s3;
        _cdn = cdn;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetReport(
        [FromQuery] string? from,
        [FromQuery] string? to)
    {
        var sessionId = Request.Headers[SessionHeader].FirstOrDefault();
        if (string.IsNullOrEmpty(sessionId))
        {
            _logger.LogWarning("Request to /reports without X-Session-Id header");
            return Unauthorized(new { error = "Unauthorized: no session" });
        }

        var userId = await _authService.GetUserIdFromSession(sessionId);
        if (string.IsNullOrEmpty(userId))
        {
            _logger.LogWarning("Session {Id} not valid", sessionId[..Math.Min(8, sessionId.Length)] + "...");
            return Unauthorized(new { error = "Unauthorized: session expired or invalid" });
        }

        if (!DateOnly.TryParseExact(from ?? string.Empty, "yyyy-MM-dd", out var fromDate))
            fromDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));

        if (!DateOnly.TryParseExact(to ?? string.Empty, "yyyy-MM-dd", out var toDate))
            toDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        if (fromDate > toDate)
            return BadRequest(new { error = "Parameter 'from' must be before 'to'" });

        var etlTimestamp = await _clickhouse.GetLastEtlTimestampAsync();
        if (etlTimestamp == null)
        {
            _logger.LogInformation("User {UserId} requested report, ETL has never run", userId);
            return Ok(new NotReadyResponse
            {
                Status = "not_ready",
                Message = "Данные ещё не обработаны. Попробуйте позже.",
                LastAvailableDate = null,
            });
        }

        var lastAvailable = await _clickhouse.GetLastAvailableDateAsync();
        if (lastAvailable == null || fromDate > lastAvailable)
        {
            _logger.LogInformation(
                "User {UserId} requested period {From}–{To}, last ETL date: {Last}",
                userId, fromDate, toDate, lastAvailable);

            return Ok(new NotReadyResponse
            {
                Status = "not_ready",
                Message = "Данные за запрошенный период ещё обрабатываются. Попробуйте позже.",
                LastAvailableDate = lastAvailable?.ToString("yyyy-MM-dd"),
            });
        }

        var effectiveTo = toDate < lastAvailable.Value ? toDate : lastAvailable.Value;
        var s3Key = $"{userId}/{effectiveTo:yyyy-MM-dd}/{etlTimestamp.Value:yyyyMMdd-HHmmss}.json";

        if (await _s3.ExistsAsync(s3Key))
        {
            var cachedUrl = _cdn.GetCdnUrl(s3Key);
            _logger.LogInformation("S3 cache HIT for user {UserId}, returning CDN URL", userId);
            return Ok(new { status = "ready", cdn_url = cachedUrl });
        }

        _logger.LogInformation("S3 MISS → query ClickHouse for user {UserId} [{From}–{To}]", userId, fromDate, effectiveTo);
        var rows = await _clickhouse.GetReportAsync(userId, fromDate, effectiveTo);

        if (rows.Count == 0)
        {
            return Ok(new NotReadyResponse
            {
                Status = "not_ready",
                Message = "Нет данных за запрошенный период.",
                LastAvailableDate = lastAvailable.Value.ToString("yyyy-MM-dd"),
            });
        }

        var summary = new ReportSummary
        {
            AvgResponseMs = Math.Round(rows.Average(r => r.AvgResponseMs), 2),
            TotalMovements = rows.Aggregate(0UL, (sum, r) => sum + r.TotalMovements),
            BatteryCycles = rows.Aggregate(0U, (sum, r) => sum + r.BatteryCycles),
            ErrorCount = rows.Aggregate(0U, (sum, r) => sum + r.ErrorCount),
        };

        var report = new ReportResponse
        {
            UserId = userId,
            Period = new ReportPeriod
            {
                From = fromDate.ToString("yyyy-MM-dd"),
                To = effectiveTo.ToString("yyyy-MM-dd"),
            },
            ProsthesisId = rows[0].ProsthesisId,
            ProsthesisModel = rows[0].ProsthesisModel,
            Summary = summary,
            Daily = rows,
        };

        var json = JsonSerializer.Serialize(report, _jsonOpts);
        _logger.LogInformation("upload to S3: {Key}", s3Key);
        await _s3.UploadAsync(s3Key, json);

        var cdnUrl = _cdn.GetCdnUrl(s3Key);
        _logger.LogInformation("return CDN URL: {Url}", cdnUrl);
        return Ok(new { status = "ready", cdn_url = cdnUrl });
    }
}
