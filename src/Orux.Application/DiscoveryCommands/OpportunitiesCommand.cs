using static Orux.Application.Ledger.DiscoveryCycle;
using static Orux.Application.Ledger.BrainInbox;

namespace Orux.Application.DiscoveryCommands;

/// <summary>Requests the opportunities operation.</summary>
public sealed record OpportunitiesCommand(BrainReceipt Item)
    : ICommand<object?>;

internal sealed class OpportunitiesHandler(
    EffortHistory Effort,
    IDiscoveryStore discoveryStore,
    DiscoveryCycle ledger)
    : ICommandHandler<OpportunitiesCommand, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(OpportunitiesCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        if (!ledger.AgentIntake() || !IsOperatorEvent(
            item.EventId) || !Effort.CanCompareEffort(item))
            return Result<object?>.Success(null);
        List<OpportunityCue> cues =
            discoveryStore.OpportunitiesOpportunityCues()
                .Select(r => new OpportunityCue(r.Origin, r.Reason, r.Reply, r.Focus)).ToList();
        foreach (OpportunityCue cue in cues)
            discoveryStore.UpdateOpportunities(item.RunId, cue.Origin);
        return Result<object?>.Success(new
        {
            intake = "agent",
            pending = cues.Select(ledger.CueEvidence).ToArray(),
            recentInvestigations = ledger.InvestigationCosts(),
            deferred =
                discoveryStore.OpportunitiesDiscoveryItems()
                    .Select(r => new { opportunity = r.Key, motivation = r.Reply }).ToList(),
        });
    }
}
