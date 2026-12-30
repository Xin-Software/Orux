namespace Orux.Application.Learning.Queries;

/// <summary>Requests check candidate data.</summary>
public sealed record CheckCandidateQuery(string Id, string Reply) : IQuery<string>;

internal sealed class CheckCandidateHandler(
    BeliefRevisionReader ledger) : ISyncQueryHandler<CheckCandidateQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(CheckCandidateQuery request, CancellationToken cancellation) =>
        Result<string>.Success(ledger.CheckCandidate(request.Id, request.Reply));
}
