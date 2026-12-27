using System.Text.Json;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.LearningQueries;

/// <summary>Requests objective progress data.</summary>
public sealed record ObjectiveProgressQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class ObjectiveProgressHandler(
    ProcedureEffortReader procedureEffortReader,
    IExecutionReader executionReader,
    ISessionStateReader sessionReader,
    ILedgerReader ledgerReader,
    LedgerAccounting accounting,
    EffortHistory Effort,
    DiscoveryCycle Discovery,
    ResourceAccounting ledger)
    : ISyncQueryHandler<ObjectiveProgressQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ObjectiveProgressQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (ledgerReader.Sync)
        {
            string run = item.RunId!;
            bool discovery = IsDiscovery(item.EventId);
            return Result<object>.Success(new
            {
                item.EventId,
                runId = run,
                layer = discovery ? "discovery" : "foreground",
                objective = ledger.CurrentObjective(item, discovery),
                elapsedSeconds = executionReader.ReadObjectiveProgress(run),
                environment =
                    sessionReader.ReadObjectiveProgress(run) ?? "none",
                context =
                    executionReader.ObjectiveProgressActivityOccurrences(run)
                        .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
                usage = accounting.UsageForRun(run, true),
                cumulative = ledger.CumulativeProgress(item, discovery),
                procedureEffort = procedureEffortReader.Read(new ProcedureEffortQuery(item)),
                recentInvestigations = discovery ? Discovery.InvestigationCosts() : null,
                limits = Effort.ExecutionPressure(run),
                commands = ledger.RecentCommands(run),
                children = executionReader.ObjectiveProgressInvocations(run).Select(r => new
                {
                    runId = r.Id,
                    workflow = r.Workflow,
                    state = r.State,
                }).ToList(),
            });
        }
    }
}
