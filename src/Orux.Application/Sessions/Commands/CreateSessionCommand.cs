namespace Orux.Application.Sessions.Commands;

/// <summary>Creates a session.</summary>
public sealed record CreateSessionCommand(
    string Owner,
    string Workflow,
    string? DraftVersion,
    string? WorkspaceId,
    string? EnvironmentId)
    : ICommand<RunSession>;

internal sealed class CreateSessionHandler(SessionManagement sessionManagement)
    : ISyncCommandHandler<CreateSessionCommand, RunSession>
{
    /// <inheritdoc />
    public Result<RunSession> Handle(CreateSessionCommand message, CancellationToken cancellation)
    {
        return Result<RunSession>.Success(sessionManagement.NewSession(
            message.Owner,
            message.Workflow,
            message.DraftVersion,
            message.WorkspaceId,
            message.EnvironmentId));
    }
}
