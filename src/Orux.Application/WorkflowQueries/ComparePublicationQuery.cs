using System.Text.Json;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests compare publication data.</summary>
public sealed record ComparePublicationQuery(JsonElement Data) : IQuery<object>;

internal sealed class ComparePublicationHandler(
    IPublicationPolicyProjection ledger) : ISyncQueryHandler<ComparePublicationQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ComparePublicationQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.ComparePublication(request.Data));
}
