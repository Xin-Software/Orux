namespace Orux.Application.Resources.Commands;

internal sealed record RecordRefusalCommand(
    string Run,
    string Reason,
    int Limit,
    int Requested,
    string Unit,
    long Remaining)
    : ICommand<int>;

internal sealed class RecordRefusalHandler(
    IRunMetadataStore metadata,
    IActivityStore activities,
    IExecutionChanges changes,
    Catalog catalog)
    : ISyncCommandHandler<RecordRefusalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordRefusalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        int added = metadata.TrySetReason(run, message.Reason);
        if (added != 0 && catalog.CurrentBlock.Value is { } block && block.Run == run)
            activities.RecordRefusal(
                run,
                block.Visit,
                message.Limit,
                message.Requested,
                message.Unit,
                message.Remaining);
        changes.Changed(run);
        return Result<int>.Success(added);
    }
}

/// <summary>Dispatches RecordRefusal requests.</summary>
public static class RecordRefusalCommandExtensions
{
    /// <summary>Executes the RecordRefusal operation.</summary>
    public static void RecordRefusal(
        this ICommandBus commands,
        string run,
        string reason,
        int limit,
        int requested,
        string unit) => _ = commands.Send<RecordRefusalCommand, int>(
            new RecordRefusalCommand(run, reason, limit, requested, unit, 0)).Require();
}
