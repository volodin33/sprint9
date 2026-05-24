using BionicProAuth.Commands;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace BionicProAuth.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IConfiguration _configuration;

    private const string CookieName = "session_id";
    private const int SessionMaxAge = 1800;

    public AuthController(IMediator mediator, IConfiguration configuration)
    {
        _mediator = mediator;
        _configuration = configuration;
    }

    [HttpPost("callback")]
    public async Task<IActionResult> Callback([FromBody] CallbackRequest request)
    {
        if (string.IsNullOrEmpty(request.Code))
            return BadRequest("Отсутствует код авторизации");

        try
        {
            var sessionId = await _mediator.Send(
                new CallbackCommand(request.Code, request.RedirectUri, request.CodeVerifier));
            SetSessionCookie(sessionId);
            return Ok(new { message = "Авторизация успешна" });
        }
        catch (Exception ex)
        {
            HttpContext.RequestServices
                .GetRequiredService<ILogger<AuthController>>()
                .LogError(ex, "Ошибка в callback авторизации");
            return StatusCode(502, "Ошибка авторизации");
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var sessionId = Request.Cookies[CookieName];
        await _mediator.Send(new LogoutCommand(sessionId));
        Response.Cookies.Delete(CookieName);
        return Ok(new { message = "Выход выполнен" });
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var sessionId = Request.Cookies[CookieName]
            ?? Request.Headers["X-Session-Id"].FirstOrDefault();

        var result = await _mediator.Send(new GetMeQuery(sessionId));

        if (result == null)
            return Unauthorized(new { error = string.IsNullOrEmpty(sessionId) ? "Сессия отсутствует" : "Сессия истекла или не найдена" });

        return Ok(new { user_id = result.UserId, email = result.Email, name = result.Name });
    }

    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok" });

    [HttpPost("test-session")]
    public async Task<IActionResult> CreateTestSession([FromBody] TestSessionRequest request)
    {
        var env = _configuration["ASPNETCORE_ENVIRONMENT"] ?? "Production";
        if (env == "Production")
            return NotFound();

        if (string.IsNullOrEmpty(request.AccessToken))
            return BadRequest("Требуется access_token");

        var sessionId = await _mediator.Send(
            new CreateTestSessionCommand(request.AccessToken, request.RefreshToken, request.ExpiresIn, request.RefreshExpiresIn));

        SetSessionCookie(sessionId);
        return Ok(new { session_id = sessionId });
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

public record CallbackRequest(string Code, string RedirectUri, string? CodeVerifier);
public record TestSessionRequest(string AccessToken, string? RefreshToken, int ExpiresIn = 120, int RefreshExpiresIn = 1800);
