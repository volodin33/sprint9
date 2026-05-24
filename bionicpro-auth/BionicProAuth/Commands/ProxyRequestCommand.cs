using BionicProAuth.Services;
using MediatR;

namespace BionicProAuth.Commands;

public record ProxyRequestResult(int StatusCode, byte[] Content, string ContentType, string NewSessionId);

public record ProxyRequestCommand(
    string SessionId,
    string Path,
    string Method,
    string? QueryString,
    Stream? Body,
    string? ContentType,
    long? ContentLength,
    bool HasTransferEncoding,
    string ReportsServiceUrl,
    string ApiUrl) : IRequest<ProxyRequestResult?>;

public class ProxyRequestCommandHandler(
    KeycloakService keycloak,
    SessionService sessions,
    IHttpClientFactory httpClientFactory,
    ILogger<ProxyRequestCommandHandler> logger)
    : IRequestHandler<ProxyRequestCommand, ProxyRequestResult?>
{
    public async Task<ProxyRequestResult?> Handle(ProxyRequestCommand request, CancellationToken cancellationToken)
    {
        var session = sessions.GetSession(request.SessionId);
        if (session == null)
            return null;

        var accessToken = session.AccessToken;
        var refreshToken = sessions.GetRefreshToken(session);
        var newAccessExpiresIn = 120;
        var newRefreshExpiresIn = 1800;

        if (sessions.IsAccessTokenExpired(session))
        {
            try
            {
                logger.LogInformation("Access token истёк для сессии {Id}, обновляем...", request.SessionId[..8] + "...");
                var tokens = await keycloak.RefreshTokenAsync(refreshToken);
                accessToken = tokens.AccessToken;
                refreshToken = tokens.RefreshToken;
                newAccessExpiresIn = tokens.ExpiresIn;
                newRefreshExpiresIn = tokens.RefreshExpiresIn;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Обновление токена не удалось, сессия инвалидирована");
                sessions.RemoveSession(request.SessionId);
                return null;
            }
        }

        var newSession = sessions.RotateSession(request.SessionId, accessToken, refreshToken,
            newAccessExpiresIn, newRefreshExpiresIn);

        var targetBaseUrl = request.Path.StartsWith("reports", StringComparison.OrdinalIgnoreCase)
            ? request.ReportsServiceUrl
            : request.ApiUrl;
        var targetUrl = $"{targetBaseUrl}/{request.Path}{request.QueryString}";

        logger.LogInformation("Проксирование {Method} {Url}", request.Method, targetUrl);

        var client = httpClientFactory.CreateClient("backend");
        var proxyRequest = new HttpRequestMessage(new HttpMethod(request.Method), targetUrl);
        proxyRequest.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
        proxyRequest.Headers.TryAddWithoutValidation("X-Session-Id", newSession.SessionId);

        if ((request.ContentLength > 0 || request.HasTransferEncoding) && request.Body != null)
        {
            proxyRequest.Content = new StreamContent(request.Body);
            if (request.ContentType != null)
                proxyRequest.Content.Headers.ContentType =
                    System.Net.Http.Headers.MediaTypeHeaderValue.Parse(request.ContentType);
        }

        var response = await client.SendAsync(proxyRequest, cancellationToken);
        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "application/json";

        return new ProxyRequestResult((int)response.StatusCode, content, contentType, newSession.SessionId);
    }
}
