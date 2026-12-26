using System.Text.Json;

namespace Orux.Application.WorkflowQueries;

internal sealed record ComparePublicationQuery(JsonElement Data) : IQuery<object>;

internal sealed class ComparePublicationHandler(
    PublicationPolicy ledger) : IQueryHandler<ComparePublicationQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ComparePublicationQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.ComparePublication(request.Data));
}
