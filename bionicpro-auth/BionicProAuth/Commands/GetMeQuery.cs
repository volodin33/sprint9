using System.IdentityModel.Tokens.Jwt;
using BionicProAuth.Services;
using MediatR;

namespace BionicProAuth.Commands;

public record MeResult(string UserId, string? Email, string? Name);

public record GetMeQuery(string? SessionId) : IRequest<MeResult?>;

public class GetMeQueryHandler(SessionService sessions, ILogger<GetMeQueryHandler> logger)
    : IRequestHandler<GetMeQuery, MeResult?>
{
    public Task<MeResult?> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.SessionId))
            return Task.FromResult<MeResult?>(null);

        var session = sessions.GetSession(request.SessionId);
        if (session == null)
            return Task.FromResult<MeResult?>(null);

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(session.AccessToken);
            var userId = jwt.Subject;
            var email = jwt.Claims.FirstOrDefault(c => c.Type == "email")?.Value;
            var name = jwt.Claims.FirstOrDefault(c => c.Type == "name")?.Value
                ?? jwt.Claims.FirstOrDefault(c => c.Type == "preferred_username")?.Value;

            return Task.FromResult<MeResult?>(new MeResult(userId, email, name));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка разбора access token для сессии {Id}", request.SessionId[..8] + "...");
            return Task.FromResult<MeResult?>(null);
        }
    }
}
