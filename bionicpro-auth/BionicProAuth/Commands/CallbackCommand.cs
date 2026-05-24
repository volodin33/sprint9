using BionicProAuth.Services;
using MediatR;

namespace BionicProAuth.Commands;

public record CallbackCommand(string Code, string RedirectUri, string? CodeVerifier) : IRequest<string>;

public class CallbackCommandHandler(KeycloakService keycloak, SessionService sessions)
    : IRequestHandler<CallbackCommand, string>
{
    public async Task<string> Handle(CallbackCommand request, CancellationToken cancellationToken)
    {
        var tokens = await keycloak.ExchangeCodeAsync(request.Code, request.RedirectUri, request.CodeVerifier);
        var session = sessions.CreateSession(
            tokens.AccessToken, tokens.RefreshToken,
            tokens.ExpiresIn, tokens.RefreshExpiresIn);
        return session.SessionId;
    }
}
