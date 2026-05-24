using System.Text.Json;
using BionicProAuth.Models;

namespace BionicProAuth.Services;

public class KeycloakService
{
    private readonly HttpClient _http;
    private readonly string _realm;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _tokenEndpoint;
    private readonly ILogger<KeycloakService> _logger;

    public KeycloakService(HttpClient http, IConfiguration configuration, ILogger<KeycloakService> logger)
    {
        _http = http;
        _logger = logger;
        var keycloakUrl = configuration["KEYCLOAK_URL"] ?? throw new InvalidOperationException("KEYCLOAK_URL не настроен");
        _realm = configuration["KEYCLOAK_REALM"] ?? throw new InvalidOperationException("KEYCLOAK_REALM не настроен");
        _clientId = configuration["KEYCLOAK_CLIENT_ID"] ?? throw new InvalidOperationException("KEYCLOAK_CLIENT_ID не настроен");
        _clientSecret = configuration["KEYCLOAK_CLIENT_SECRET"] ?? throw new InvalidOperationException("KEYCLOAK_CLIENT_SECRET не настроен");
        _tokenEndpoint = $"{keycloakUrl}/realms/{_realm}/protocol/openid-connect/token";
    }

    public async Task<TokenPair> ExchangeCodeAsync(string code, string redirectUri, string? codeVerifier)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["code"] = code,
            ["redirect_uri"] = redirectUri
        };

        if (!string.IsNullOrEmpty(codeVerifier))
            form["code_verifier"] = codeVerifier;

        return await PostTokenRequest(form);
    }

    public async Task<TokenPair> RefreshTokenAsync(string refreshToken)
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = _clientId,
            ["client_secret"] = _clientSecret,
            ["refresh_token"] = refreshToken
        };

        return await PostTokenRequest(form);
    }

    private async Task<TokenPair> PostTokenRequest(Dictionary<string, string> form)
    {
        var response = await _http.PostAsync(_tokenEndpoint, new FormUrlEncodedContent(form));

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Запрос токена к Keycloak завершился ошибкой: {Status} {Body}", response.StatusCode, body);
            throw new InvalidOperationException($"Keycloak вернул {response.StatusCode}");
        }

        var json = await response.Content.ReadAsStringAsync();
        var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return new TokenPair
        {
            AccessToken = root.GetProperty("access_token").GetString() ?? string.Empty,
            RefreshToken = root.GetProperty("refresh_token").GetString() ?? string.Empty,
            ExpiresIn = root.GetProperty("expires_in").GetInt32(),
            RefreshExpiresIn = root.GetProperty("refresh_expires_in").GetInt32()
        };
    }
}
