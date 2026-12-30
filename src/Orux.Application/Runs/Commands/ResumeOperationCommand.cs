namespace Orux.Application.Runs.Commands;

internal sealed record ResumeOperationCommand(string Run)
    : ICommand<int>;

internal sealed class ResumeOperationHandler(
    IRunMetadataReader metadata,
    ExecutionLifecycle ledger)
    : ISyncCommandHandler<ResumeOperationCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ResumeOperationCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        if (metadata.GetStateById(run)
            is string state && state is "suspended" or "running")
            ledger.Change(
                run,
                "resuming");
        return Result<int>.Success(0);
    }
}

/// <summary>Dispatches ResumeOperation requests.</summary>
public static class ResumeOperationCommandExtensions
{
    /// <summary>Executes the ResumeOperation command.</summary>
    public static void ResumeOperation(this ICommandBus commands, string run) =>
        _ = commands.Send<ResumeOperationCommand, int>(new(run)).Require();
}
