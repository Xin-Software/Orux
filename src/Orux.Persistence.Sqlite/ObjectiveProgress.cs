using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.DiscoveryCycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ResourceAccounting(
    SqliteWriteContext writer,
    BudgetPolicy Budget,
    EffortHistory Effort,
    SqliteExecutionRecords Records,
    SqliteAccounting accounting)
{
    // The two indexes bind continuations to an event or item, independent of session reuse.
    internal object CumulativeProgress(BrainReceipt item, bool discovery) =>
        writer.Usage.Attempts.CumulativeProgress(
                                discovery,
                                discovery ? item.Text : item.EventId).Select(r => new
                                {
                                    activations = r.Activations,
                                    requests = r.Requests,
                                    inputTokens = r.InputTokens,
                                    outputTokens = r.OutputTokens,
                                    unsettled = r.Unsettled,
                                    commands = r.Commands,
                                    nonzeroExits = r.NonzeroExits,
                                }).Single();

    internal object RecentCommands(string run) =>
        writer.Dispatch.LocalCalls.RecentCommands(run).Select(r => new
        {
            callId = r.Id,
            status = r.Status,
            exitCode = r.ExitCode is null ? (int?)null : r.ExitCode.Value,
            started = r.Started,
            settled = r.Settled,
        }).ToList();

    internal object? CurrentObjective(BrainReceipt item, bool discovery) =>
        discovery
            ? writer.Discovery.DiscoveryItems.ReadCurrentObjective(item.RunId)
            : writer.Conversation.FocusPins.GetObjectiveByEvent(item.EventId);
}

internal sealed record ObjectiveProgressQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class ObjectiveProgressHandler(
    SqliteWriteContext writer,
    SqliteAccounting accounting,
    EffortHistory Effort,
    DiscoveryCycle Discovery,
    ResourceAccounting ledger)
    : QueryHandler<ObjectiveProgressQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ObjectiveProgressQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            string run = item.RunId!;
            bool discovery = IsDiscovery(item.EventId);
            return new
            {
                item.EventId,
                runId = run,
                layer = discovery ? "discovery" : "foreground",
                objective = ledger.CurrentObjective(item, discovery),
                elapsedSeconds = writer.Execution.Runs.ReadObjectiveProgress(run),
                environment =
                    writer.Session.Sessions.ReadObjectiveProgress(run) ?? "none",
                context =
                    writer.Execution.ActivityOccurrences.ObjectiveProgress(run)
                        .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
                usage = accounting.UsageForRun(run, true),
                cumulative = ledger.CumulativeProgress(item, discovery),
                procedureEffort = writer.Queries.Get<ProcedureEffortQuery, object[]>(
                    new ProcedureEffortQuery(item)).Value,
                recentInvestigations = discovery ? Discovery.InvestigationCosts() : null,
                limits = Effort.ExecutionPressure(run),
                commands = ledger.RecentCommands(run),
                children = writer.Execution.Invocations.ObjectiveProgress(run).Select(r => new
                {
                    runId = r.Id,
                    workflow = r.Workflow,
                    state = r.State,
                }).ToList(),
            };
        }
    }
}

internal sealed record ResourcePressureQuery()
    : IQuery<object>;

internal sealed class ResourcePressureHandler(SqliteWriteContext writer)
    : QueryHandler<ResourcePressureQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(ResourcePressureQuery message)
    {
        lock (writer.Sync)
            return new
            {
                scope = "installation",
                commitments = writer.Promise.BrainPromises.ReadResourcePressureCount(),
                nextReview = writer.Promise.BrainPromises.ReadResourcePressure(),
                inbox = writer.Brain.BrainInbox.ReadResourcePressureCount(),
                waitingOperators = writer.Brain.BrainInbox.ReadResourcePressure(),
                discovery = writer.Discovery.DiscoveryItems.ReadResourcePressure(),
                storage = new
                {
                    source = "SQLite",
                    allocatedPages = writer.Scalar("PRAGMA page_count"),
                    reusablePages = writer.Scalar("PRAGMA freelist_count"),
                    pageBytes = writer.Scalar("PRAGMA page_size"),
                    maximumPages = writer.Scalar("PRAGMA max_page_count"),
                },
            };
    }
}
