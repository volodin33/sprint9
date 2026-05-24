using BionicProAuth.Services;
using MediatR;

namespace BionicProAuth.Commands;

public record CreateTestSessionCommand(
    string AccessToken,
    string? RefreshToken,
    int ExpiresIn,
    int RefreshExpiresIn) : IRequest<string>;

public class CreateTestSessionCommandHandler(SessionService sessions)
    : IRequestHandler<CreateTestSessionCommand, string>
{
    public Task<string> Handle(CreateTestSessionCommand request, CancellationToken cancellationToken)
    {
        var session = sessions.CreateSession(
            request.AccessToken,
            request.RefreshToken ?? "test-refresh-token",
            request.ExpiresIn,
            request.RefreshExpiresIn);
        return Task.FromResult(session.SessionId);
    }
}
