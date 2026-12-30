using System.Text.Json.Serialization;
using Orux.Core;
using System.Text.Json;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests compare publication data.</summary>
public sealed record ComparePublicationQuery(JsonElement Data) : IQuery<PublicationComparison>;

internal sealed class ComparePublicationHandler(
    PublicationPolicyReader ledger)
        : ISyncQueryHandler<ComparePublicationQuery, PublicationComparison>
{
    /// <inheritdoc />
    public Result<PublicationComparison> Handle(
        ComparePublicationQuery request,
        CancellationToken cancellation) =>
        Result<PublicationComparison>.Success(ledger.ComparePublication(request.Data));
}

/// <summary>Compares two published workflow revisions.</summary>
public sealed record PublicationComparison(
    [property: JsonPropertyName("previous")] string? Previous,
    [property: JsonPropertyName("author")] string Author,
    [property: JsonPropertyName("rationale")] string Rationale,
    [property: JsonPropertyName("evidence")] string Evidence,
    [property: JsonPropertyName("created")] string Created,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("before")] WorkflowDesign? Before,
    [property: JsonPropertyName("after")] WorkflowDesign? After);
