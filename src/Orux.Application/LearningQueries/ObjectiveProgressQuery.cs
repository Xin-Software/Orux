using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.DiscoveryCycle;

namespace Orux.Application.LearningQueries;

/// <summary>Requests objective progress data.</summary>
public sealed record ObjectiveProgressQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class ObjectiveProgressHandler(
    ProcedureEffortReader procedureEffortReader,
    ExecutionTables executionTables,
    SessionTables sessionTables,
    LedgerStorage writer,
    LedgerAccounting accounting,
    EffortHistory Effort,
    DiscoveryCycle Discovery,
    ResourceAccounting ledger)
    : IQueryHandler<ObjectiveProgressQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ObjectiveProgressQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            string run = item.RunId!;
            bool discovery = IsDiscovery(item.EventId);
            return Result<object>.Success(new
            {
                item.EventId,
                runId = run,
                layer = discovery ? "discovery" : "foreground",
                objective = ledger.CurrentObjective(item, discovery),
                elapsedSeconds = executionTables.Runs.ReadObjectiveProgress(run),
                environment =
                    sessionTables.Sessions.ReadObjectiveProgress(run) ?? "none",
                context =
                    executionTables.ActivityOccurrences.ObjectiveProgress(run)
                        .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
                usage = accounting.UsageForRun(run, true),
                cumulative = ledger.CumulativeProgress(item, discovery),
                procedureEffort = procedureEffortReader.Read(new ProcedureEffortQuery(item)),
                recentInvestigations = discovery ? Discovery.InvestigationCosts() : null,
                limits = Effort.ExecutionPressure(run),
                commands = ledger.RecentCommands(run),
                children = executionTables.Invocations.ObjectiveProgress(run).Select(r => new
                {
                    runId = r.Id,
                    workflow = r.Workflow,
                    state = r.State,
                }).ToList(),
            });
        }
    }
}
