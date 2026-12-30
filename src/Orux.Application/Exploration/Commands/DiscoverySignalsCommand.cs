namespace Orux.Application.Exploration.Commands;

/// <summary>Requests the discovery signals operation.</summary>
public sealed record DiscoverySignalsCommand(BrainReceipt Item)
    : ICommand<object>;

internal sealed class DiscoverySignalsHandler(
    IDiscoveryStore discoveryStore,
    DiscoveryEvidence discoveryEvidence)
    : ISyncCommandHandler<DiscoverySignalsCommand, object>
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
            discoveryStore.RecordSignals(item.RunId, s.Item);
        return Result<object>.Success(signals.Select(
            s => new
            {
                s.Relevance,
                evidence = discoveryEvidence.FindingCue(
                item,
                s.Id,
                s.Revision)
            }).ToArray());
    }
}
