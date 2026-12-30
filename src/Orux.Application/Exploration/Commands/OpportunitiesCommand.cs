using static Orux.Application.Exploration.DiscoverySignals;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.Exploration.Commands;

/// <summary>Requests the opportunities operation.</summary>
public sealed record OpportunitiesCommand(BrainReceipt Item)
    : ICommand<object?>;

internal sealed class OpportunitiesHandler(
    EffortHistoryReader effortReader,
    IDiscoveryStore discoveryStore,
    DiscoveryQueue discoveryQueue,
    DiscoveryCycleReader discoveryReader,
    DiscoveryEvidence discoveryEvidence)
    : ISyncCommandHandler<OpportunitiesCommand, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(OpportunitiesCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (!discoveryQueue.AgentIntake() || !IsOperatorEvent(
            item.EventId) || !effortReader.CanCompareEffort(item))
            return Result<object?>.Success(null);
        List<OpportunityCue> cues =
            discoveryStore.OpportunitiesOpportunityCues()
                .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus)).ToList();
        foreach (OpportunityCue cue in cues)
            discoveryStore.MarkPresented(item.RunId, cue.Origin);
        return Result<object?>.Success(new
        {
            intake = "agent",
            pending = cues.Select(discoveryEvidence.CueEvidence).ToArray(),
            recentInvestigations = discoveryReader.InvestigationCosts(),
            deferred =
                discoveryStore.OpportunitiesDiscoveryItems()
                    .Select(r => new { opportunity = r.Key, motivation = r.Reply }).ToList(),
        });
    }
}
