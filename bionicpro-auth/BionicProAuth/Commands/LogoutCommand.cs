using BionicProAuth.Services;
using MediatR;

namespace BionicProAuth.Commands;

public record LogoutCommand(string? SessionId) : IRequest;

public class LogoutCommandHandler(SessionService sessions) : IRequestHandler<LogoutCommand>
{
    public Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(request.SessionId))
            sessions.RemoveSession(request.SessionId);
        return Task.CompletedTask;
    }
}
