using System.Collections.Concurrent;
using BionicProAuth.Models;

namespace BionicProAuth.Services;

public class SessionService(TokenService tokenService, ILogger<SessionService> logger)
{
    private readonly ConcurrentDictionary<string, Session> _sessions = new();
    private readonly TimeSpan _sessionLifetime = TimeSpan.FromMinutes(30);

    public Session CreateSession(string accessToken, string refreshToken, int accessExpiresIn, int refreshExpiresIn)
    {
        var sessionId = Guid.NewGuid().ToString("N");
        var session = new Session
        {
            SessionId = sessionId,
            AccessToken = accessToken,
            EncryptedRefreshToken = tokenService.Encrypt(refreshToken),
            AccessTokenExpiresAt = DateTime.UtcNow.AddSeconds(accessExpiresIn - 10),
            ExpiresAt = DateTime.UtcNow.Add(_sessionLifetime)
        };
        _sessions[sessionId] = session;
        logger.LogInformation("Сессия создана: {SessionId}", sessionId[..8] + "...");
        return session;
    }

    public Session? GetSession(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
            return null;

        if (session.ExpiresAt < DateTime.UtcNow)
        {
            _sessions.TryRemove(sessionId, out _);
            return null;
        }

        return session;
    }

    public Session RotateSession(string oldSessionId, string accessToken, string refreshToken,
        int accessExpiresIn, int refreshExpiresIn)
    {
        _sessions.TryRemove(oldSessionId, out _);
        return CreateSession(accessToken, refreshToken, accessExpiresIn, refreshExpiresIn);
    }

    public void RemoveSession(string sessionId)
    {
        _sessions.TryRemove(sessionId, out _);
        logger.LogInformation("Сессия удалена: {SessionId}", sessionId[..8] + "...");
    }

    public string GetRefreshToken(Session session)
        => tokenService.Decrypt(session.EncryptedRefreshToken);

    public bool IsAccessTokenExpired(Session session)
        => session.AccessTokenExpiresAt < DateTime.UtcNow;
}
