using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json;

namespace Orux.Application.Learning.Queries;

/// <summary>Requests objective progress data.</summary>
public sealed record ObjectiveProgressQuery(BrainReceipt Item)
    : IQuery<object>;

internal sealed class ObjectiveProgressHandler(
    ProcedureEffortReader procedureEffortReader,
    IRunMetadataReader metadata,
    IActivityReader activities,
    IInvocationReader invocationData,
    ISessionStateReader sessionReader,
    AccountingReader accounting,
    EffortHistoryReader Effort,
    DiscoveryCycleReader Discovery,
    ObjectiveProgressReader ledger)
    : ISyncQueryHandler<ObjectiveProgressQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ObjectiveProgressQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        string run = item.RunId!;
        bool discovery = IsDiscovery(item.EventId);
        return Result<object>.Success(new
        {
            item.EventId,
            runId = run,
            layer = discovery ? "discovery" : "foreground",
            objective = ledger.CurrentObjective(item, discovery),
            elapsedSeconds = metadata.ReadObjectiveProgress(run),
            environment =
                sessionReader.ReadObjectiveProgress(run) ?? "none",
            context =
                activities.ObjectiveProgressActivityOccurrences(run)
                    .Select(r => JsonSerializer.Deserialize<JsonElement?>(r)).SingleOrDefault(),
            usage = accounting.UsageForRun(run, true),
            cumulative = ledger.CumulativeProgress(item, discovery),
            procedureEffort = procedureEffortReader.Read(new ProcedureEffortQuery(item)),
            recentInvestigations = discovery ? Discovery.InvestigationCosts() : null,
            limits = Effort.ExecutionPressure(run),
            commands = ledger.RecentCommands(run),
            children = invocationData.ObjectiveProgressInvocations(run).Select(r => new
            {
                runId = r.Id,
                workflow = r.Workflow,
                state = r.State,
            }).ToList(),
        });
    }
}
