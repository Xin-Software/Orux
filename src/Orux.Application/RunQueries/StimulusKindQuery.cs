using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record StimulusKindQuery(BrainReceipt Item) : IQuery<string>;

internal sealed class StimulusKindHandler(
    ActivationContext ledger) : IQueryHandler<StimulusKindQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(StimulusKindQuery request, CancellationToken cancellation) =>
        Result<string>.Success(ledger.StimulusKind(request.Item));
}
