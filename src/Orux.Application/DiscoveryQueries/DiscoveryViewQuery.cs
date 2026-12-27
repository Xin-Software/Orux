using Orux.Core;

namespace Orux.Application.DiscoveryQueries;

/// <summary>Requests discovery view data.</summary>
public sealed record DiscoveryViewQuery(BrainReceipt Item) : IQuery<object>;

internal sealed class DiscoveryViewHandler(
    DiscoveryCycle ledger) : IQueryHandler<DiscoveryViewQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(DiscoveryViewQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.DiscoveryView(request.Item));
}
