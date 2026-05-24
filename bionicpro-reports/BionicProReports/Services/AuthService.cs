namespace BionicProReports.Services;

public class AuthService
{
    private readonly HttpClient _http;
    private readonly string _authServiceUrl;
    private readonly ILogger<AuthService> _logger;

    public AuthService(HttpClient http, IConfiguration configuration, ILogger<AuthService> logger)
    {
        _http = http;
        _logger = logger;
        _authServiceUrl = configuration["AUTH_SERVICE_URL"]
            ?? throw new InvalidOperationException("AUTH_SERVICE_URL is not configured");
    }

    public async Task<string?> GetUserIdFromSession(string sessionId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{_authServiceUrl}/auth/me");
        request.Headers.TryAddWithoutValidation("X-Session-Id", sessionId);

        try
        {
            var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("auth/me returned {Status} for session {Id}",
                    response.StatusCode, sessionId[..Math.Min(8, sessionId.Length)] + "...");
                return null;
            }

            var json = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            return json.GetProperty("user_id").GetString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to validate session via bionicpro-auth");
            return null;
        }
    }
}
