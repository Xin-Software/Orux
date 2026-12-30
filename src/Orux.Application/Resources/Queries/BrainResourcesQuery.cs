using System.Text.Json;

namespace Orux.Application.Resources.Queries;

/// <summary>Requests brain resources data.</summary>
public sealed record BrainResourcesQuery(JsonElement Request) : IQuery<object>;

internal sealed class BrainResourcesHandler(
    BrainResourceReader ledger) : ISyncQueryHandler<BrainResourcesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(BrainResourcesQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.BrainResources(request.Request));
}
