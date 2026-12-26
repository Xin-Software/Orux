using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class ExecutionRecovery(
    SqliteWriteContext writer)
{
    internal bool AmbiguousEffects(string run) =>
        PendingDelegation(run) || writer.Dispatch.LocalIntents.ReadLocalUncertain(run) != null ||
        writer.Execution.Invocations.ReadAmbiguousEffects(run) != null;

    internal bool PendingDelegation(string run) =>
        writer.Dispatch.External.GetKeyByRun(run) != null &&
        writer.Dispatch.External.GetValueByRun(run) is not string;
}

internal sealed record RemainingAgeQuery(Run Run)
    : IQuery<TimeSpan>;

internal sealed class RemainingAgeHandler(
    SqliteWriteContext writer,
    ExecutionLimits limits)
    : QueryHandler<RemainingAgeQuery, TimeSpan>
{
    /// <inheritdoc />
    protected override TimeSpan Execute(RemainingAgeQuery message)
    {
        Run run = message.Run;
        lock (writer.Sync)
        {
            string created =
                writer.Execution.Runs.ReadRemainingAge(run.RunId) as string ?? run.CreatedAt;
            return DateTimeOffset.Parse(created).AddSeconds(limits.RunAgeSeconds) -
                DateTimeOffset.UtcNow;
        }
    }
}

internal sealed record IsCancellingQuery(string Run)
    : IQuery<bool>;

internal sealed class IsCancellingHandler(SqliteWriteContext writer)
    : QueryHandler<IsCancellingQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(IsCancellingQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return writer.Execution.Runs.GetStateById(run) as string ==
                "cancelling";
    }
}

internal sealed record OperationUncertainQuery(string Run, string Visit)
    : IQuery<bool>;

internal sealed class OperationUncertainHandler(
    SqliteWriteContext writer,
    ExecutionRecovery ledger)
    : QueryHandler<OperationUncertainQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(OperationUncertainQuery message)
    {
        string run = message.Run;
        string visit = message.Visit;
        lock (writer.Sync)
        {
            if (ledger.PendingDelegation(run))
                return true;
            return writer.Dispatch.LocalIntents.ReadOperationUncertain(run)
                    != null ||
                writer.Dispatch.LocalCalls.ReadOperationUncertain(run, visit) != null ||
                writer.Usage.Attempts.ReadOperationUncertain(run, visit) != null ||
                writer.Execution.Invocations.ReadHasUnsettledChildren(run, visit) != null;
        }
    }
}

internal sealed record AmbiguousQuery(string Run)
    : IQuery<bool>;

internal sealed class AmbiguousHandler(
    SqliteWriteContext writer,
    SqliteAccounting accounting,
    ExecutionRecovery ledger)
    : QueryHandler<AmbiguousQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(AmbiguousQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return accounting.HasOpenAttempt(run) || ledger.AmbiguousEffects(run);
    }
}
