using Orux.Core;

namespace Orux.Application.ConversationQueries;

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
    IExecutionReader executionReader,
    AccountingReader accounting,
    ExecutionLimits Limits)
{
    internal Evidence Read(SnapshotQuery message)
    {
        string run = message.Run;
        Usage usage = accounting.UsageForRun(run, true);
        Usage rootUsage = executionReader.HasChild(run)
            ? accounting.UsageForRun(executionReader.BudgetRoot(run), true)
            : usage;
        long revision = Convert.ToInt64(
            executionReader.GetRecordRevisionById(run));
        long failures = Convert.ToInt64(
            dispatchReader.ReadSnapshot(run));
        string? state = executionReader.GetStateById(run);
        return new(
            revision,
            state != "completed",
            usage,
            Math.Max(0, Limits.Calls - rootUsage.Calls),
            failures);
    }
}
