namespace Orux.Application.Sessions.Commands;

/// <summary>Continues a session.</summary>
public sealed record ContinueSessionCommand(
    string Owner,
    string Session,
    string Run)
    : ICommand<Run>;

internal sealed class ContinueSessionHandler(SessionRelease sessionRelease)
    : ISyncCommandHandler<ContinueSessionCommand, Run>
{
    /// <inheritdoc />
    public Result<Run> Handle(ContinueSessionCommand message, CancellationToken cancellation)
    {
        return Result<Run>.Success(
            sessionRelease.ReleaseBlocker(message.Owner, message.Session, message.Run));
    }
}
