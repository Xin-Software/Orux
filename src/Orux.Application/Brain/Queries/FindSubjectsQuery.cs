namespace Orux.Application.Brain.Queries;

/// <summary>Requests find subjects data.</summary>
public sealed record FindSubjectsQuery(string Query, long Offset) : IQuery<SubjectPage>;

internal sealed class FindSubjectsHandler(
    ConversationAttentionReader ledger) : ISyncQueryHandler<FindSubjectsQuery, SubjectPage>
{
    /// <inheritdoc />
    public Result<SubjectPage> Handle(FindSubjectsQuery request, CancellationToken cancellation) =>
        Result<SubjectPage>.Success(ledger.FindSubjects(request.Query, request.Offset));
}
