namespace Orux.Application.Conversations.Queries;

/// <summary>Reads snapshot.</summary>
public sealed record SnapshotQuery(string Run)
    : IQuery<Evidence>;

internal sealed class SnapshotHandler(SnapshotReader reader)
    : ISyncQueryHandler<SnapshotQuery, Evidence>
{
    /// <inheritdoc />
    public Result<Evidence> Handle(
        SnapshotQuery message,
        CancellationToken cancellation) =>
        Result<Evidence>.Success(reader.Read(message));
}

internal sealed class SnapshotReader(
    IDispatchReader dispatchReader,
    IInvocationReader invocationData,
    IRunMetadataReader metadata,
    AccountingReader accounting,
    ExecutionLimits Limits)
{
    internal Evidence Read(SnapshotQuery message)
    {
        string run = message.Run;
        Usage usage = accounting.UsageForRun(run, true);
        Usage rootUsage = invocationData.HasChild(run)
            ? accounting.UsageForRun(invocationData.BudgetRoot(run), true)
            : usage;
        long revision = Convert.ToInt64(
            metadata.GetRecordRevisionById(run));
        long failures = Convert.ToInt64(
            dispatchReader.ReadSnapshot(run));
        string? state = metadata.GetStateById(run);
        return new(
            revision,
            state != "completed",
            usage,
            Math.Max(0, Limits.Calls - rootUsage.Calls),
            failures);
    }
}
