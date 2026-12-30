namespace Orux.Application.Runs.Commands;

internal sealed record ReleaseCommand(string Run)
    : ICommand<int>;

internal sealed class ReleaseHandler(
    IRunMetadataStore metadata,
    SessionCheckouts sessionCheckouts,
    InvocationOriginReader reader)
    : ISyncCommandHandler<ReleaseCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReleaseCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        metadata.ReleaseDispatch(run);
        sessionCheckouts.ReleaseIfIdle(reader.Read(new(run)).Root);
        return Result<int>.Success(0);
    }
}

/// <summary>Dispatches Release requests.</summary>
public static class ReleaseCommandExtensions
{
    /// <summary>Executes the Release command.</summary>
    public static void Release(this ICommandBus commands, string run) =>
        _ = commands.Send<ReleaseCommand, int>(new(run)).Require();
}
