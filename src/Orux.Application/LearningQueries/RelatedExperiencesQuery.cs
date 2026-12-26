using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Application.LearningQueries;

internal sealed record RelatedExperiencesQuery(
    BrainReceipt Item,
    JsonObject Request) : IQuery<object?>;

internal sealed class RelatedExperiencesHandler(
    EffortHistory ledger) : IQueryHandler<RelatedExperiencesQuery, object?>
{
    /// <inheritdoc />
    public Result<object?> Handle(
        RelatedExperiencesQuery request,
        CancellationToken cancellation) =>
        Result<object?>.Success(ledger.RelatedExperiences(request.Item, request.Request));
}
