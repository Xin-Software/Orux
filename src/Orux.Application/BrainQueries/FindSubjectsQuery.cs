namespace Orux.Application.BrainQueries;

internal sealed record FindSubjectsQuery(string Query, long Offset) : IQuery<object>;

internal sealed class FindSubjectsHandler(
    ConversationAttention ledger) : IQueryHandler<FindSubjectsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(FindSubjectsQuery request, CancellationToken cancellation) =>
        Result<object>.Success(ledger.FindSubjects(request.Query, request.Offset));
}
