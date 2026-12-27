namespace Orux.Application.BrainQueries;

/// <summary>Requests activation view data.</summary>
public sealed record ActivationViewQuery(BrainReceipt Item)
    : IQuery<string>;

internal sealed class ActivationViewHandler(
    ILedgerReader ledgerReader,
    BrainStimulus ledger)
    : ISyncQueryHandler<ActivationViewQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ActivationViewQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        lock (ledgerReader.Sync)
            return Result<string>.Success(ledger.Stimulus(item, null, []));
    }
}
