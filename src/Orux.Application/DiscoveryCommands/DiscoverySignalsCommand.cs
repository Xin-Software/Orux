using Orux.Core;

namespace Orux.Application.DiscoveryCommands;

/// <summary>Requests the discovery signals operation.</summary>
public sealed record DiscoverySignalsCommand(BrainReceipt Item)
    : ICommand<object>;

internal sealed class DiscoverySignalsHandler(
    DiscoveryTables discoveryTables,
    DiscoveryCycle ledger)
    : ICommandHandler<DiscoverySignalsCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoverySignalsCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        var signals = discoveryTables.DiscoverySignals.DiscoverySignals().Select(r => new
        {
            Item = r.Item,
            Id = r.Document,
            Revision = r.Revision,
            Relevance = r.Relevance,
        }).ToList();
        foreach (var s in signals)
            discoveryTables.DiscoveryPresented.InsertDiscoverySignals(item.RunId, s.Item);
        return Result<object>.Success(signals.Select(
            s => new
            {
                s.Relevance,
                evidence = ledger.FindingCue(
                item,
                s.Id,
                s.Revision)
            }).ToArray());
    }
}
