namespace Orux.Application.Runs.Queries;

/// <summary>Requests stimulus kind data.</summary>
public sealed record StimulusKindQuery(BrainReceipt Item) : IQuery<string>;

internal sealed class StimulusKindHandler(
    ActivationContext ledger) : ISyncQueryHandler<StimulusKindQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(StimulusKindQuery request, CancellationToken cancellation) =>
        Result<string>.Success(ledger.StimulusKind(request.Item));
}
