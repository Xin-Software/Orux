namespace Orux.Application.DiscoveryCommands;

/// <summary>Requests the discovery signals operation.</summary>
public sealed record DiscoverySignalsCommand(BrainReceipt Item)
    : ICommand<object>;

internal sealed class DiscoverySignalsHandler(
    IDiscoveryStore discoveryStore,
    DiscoveryCycle ledger)
    : ICommandHandler<DiscoverySignalsCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoverySignalsCommand message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        var signals = discoveryStore.DiscoverySignals().Select(r => new
        {
            Item = r.Item,
            Id = r.Document,
            Revision = r.Revision,
            Relevance = r.Relevance,
        }).ToList();
        foreach (var s in signals)
            discoveryStore.InsertDiscoverySignals(item.RunId, s.Item);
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
