using System.Text.Json;

namespace Orux.Application.ResourceQueries;

internal sealed record BrainResourcesQuery(JsonElement Request) : IQuery<object>;

internal sealed class BrainResourcesHandler(
    ResourceAccounting ledger) : IQueryHandler<BrainResourcesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BrainResourcesQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.BrainResources(request.Request));
}
