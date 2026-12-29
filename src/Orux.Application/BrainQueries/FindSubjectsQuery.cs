namespace Orux.Application.BrainQueries;

/// <summary>Requests find subjects data.</summary>
public sealed record FindSubjectsQuery(string Query, long Offset) : IQuery<object>;

internal sealed class FindSubjectsHandler(
    IConversationAttentionProjection ledger) : ISyncQueryHandler<FindSubjectsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FindSubjectsQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.FindSubjects(request.Query, request.Offset));
}
