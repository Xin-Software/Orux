namespace Orux.Application.BrainQueries;

/// <summary>Requests activation view data.</summary>
public sealed record ActivationViewQuery(BrainReceipt Item)
    : IQuery<string>;

internal sealed class ActivationViewHandler(
    IBrainStimulusProjection ledger)
    : ISyncQueryHandler<ActivationViewQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ActivationViewQuery message, CancellationToken cancellation)
    {
        BrainReceipt item = message.Item;
        return Result<string>.Success(ledger.Stimulus(item, null, []));
    }
}
