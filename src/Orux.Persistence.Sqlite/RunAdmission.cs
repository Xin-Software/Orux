using Orux.Application;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteRunLifecycle
{
    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run) =>
        writer.Queries.Get<PolicyCurrentQuery, bool>(
            new PolicyCurrentQuery(run)).Value;

    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        writer.Queries.Get<FindPriorRunQuery, Run?>(
            new FindPriorRunQuery(owner, key, fingerprint)).Value;

    /// <inheritdoc />
    public Run Get(string owner, string id) => writer.Queries.Get<GetRunQuery, Run>(
        new GetRunQuery(owner, id)).Value;

    /// <summary>Lists runs for the owner.</summary>
    public List<Run> List(string owner) =>
        writer.Queries.Get<ListRunsQuery, List<Run>>(
            new ListRunsQuery(owner)).Value;

    /// <summary>Requests cancellation of a run owned by the caller.</summary>
    public Run Cancel(string owner, string id) => writer.Commands.Send<CancelRunCommand, Run>(
            new CancelRunCommand(owner, id)).Value;
}

internal sealed record PolicyCurrentQuery(Run Run)
    : IQuery<bool>;

internal sealed class PolicyCurrentHandler(
    SqliteWriteContext writer,
    WorkflowCalls Calls,
    Catalog Catalog,
    SqliteToolOperations Tools)
    : QueryHandler<PolicyCurrentQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(PolicyCurrentQuery message)
    {
        Run run = message.Run;
        lock (writer.Sync)
        {
            if (!Calls.InvocationPolicyCurrent(run.RunId) || !(
                Catalog.Builtins.GetValueOrDefault(run.Workflow) == run.WorkflowVersion
                || Catalog.Known(run.WorkflowVersion)
            ))
                return false;
            if (!Tools.HasProviderSnapshot(run.RunId))
                return false;
            return writer.Execution.Runs.GetRevisionByRun(run.RunId) as string ==
                Catalog.RunPolicyRevision
                    && Tools.ProviderSnapshotCurrent(run.RunId);
        }
    }
}

internal sealed record ListRunsQuery(string Owner)
    : IQuery<List<Run>>;

internal sealed class ListRunsHandler(SqliteWriteContext writer)
    : QueryHandler<ListRunsQuery, List<Run>>
{
    /// <inheritdoc />
    protected override List<Run> Execute(ListRunsQuery message)
    {
        string owner = message.Owner;
        lock (writer.Sync)
            return writer.Execution.Runs.List(owner)
                .Select(r => ReadRun(r) with { ResultOmitted = r.Omitted }).ToList();
    }
}

internal sealed record CancelRunCommand(string Owner, string Id)
    : ICommand<Run>;

internal sealed class CancelRunHandler(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    SqliteRunLifecycle ledger)
    : CommandHandler<CancelRunCommand, Run>
{
    /// <inheritdoc />
    protected override Run Execute(CancelRunCommand message)
    {
        string id = message.Id;
        Run run = ledger.Get(message.Owner, id);
        if (run.State is "queued" or "running" or "resuming" or "suspended")
        {
            ledger.Change(id, run.State == "queued" ? "cancelled" : "cancelling");
            ledger.CloseInteraction(id, "cancelled");
        }
        Run result = ledger.Get(message.Owner, id);
        if (result.State == "cancelling")
            writer.AfterCommit(() => Active.Signal(id));
        return result;
    }
}
