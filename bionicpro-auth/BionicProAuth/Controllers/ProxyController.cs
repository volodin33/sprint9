using BionicProAuth.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BionicProAuth.Controllers;

[ApiController]
[Route("api/{**path}")]
public class ProxyController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ProxyController> _logger;

    private const string CookieName = "session_id";
    private const int SessionMaxAge = 1800;

    public ProxyController(IMediator mediator, IConfiguration configuration, ILogger<ProxyController> logger)
    {
        _mediator = mediator;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    [HttpPost]
    [HttpPut]
    [HttpDelete]
    [HttpPatch]
    public async Task<IActionResult> Proxy(string path)
    {
        var sessionId = Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(sessionId))
            return Unauthorized("Сессия отсутствует");

        ProxyRequestResult? result;
        try
        {
            result = await _mediator.Send(new ProxyRequestCommand(
                SessionId: sessionId,
                Path: path,
                Method: Request.Method,
                QueryString: Request.QueryString.Value,
                Body: Request.Body,
                ContentType: Request.ContentType,
                ContentLength: Request.ContentLength,
                HasTransferEncoding: Request.Headers.ContainsKey("Transfer-Encoding"),
                ReportsServiceUrl: _configuration["REPORTS_SERVICE_URL"] ?? "http://bionicpro-reports:80",
                ApiUrl: _configuration["API_URL"] ?? "http://localhost:8000"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка проксирования запроса для пути {Path}", path);
            return StatusCode(502, "Сервис недоступен");
        }

        if (result == null)
        {
            Response.Cookies.Delete(CookieName);
            return Unauthorized("Сессия истекла, необходимо войти снова");
        }

        SetSessionCookie(result.NewSessionId);
        Response.StatusCode = result.StatusCode;
        return new FileContentResult(result.Content, result.ContentType);
    }

    private void SetSessionCookie(string sessionId)
    {
        Response.Cookies.Append(CookieName, sessionId, new CookieOptions
        {
            HttpOnly = true,
            Secure = false,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromSeconds(SessionMaxAge)
        });
    }
}
