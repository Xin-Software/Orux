using static Orux.Application.Ledger.ConversationAttention;

namespace Orux.Application.BrainQueries;

internal sealed record WorkingContextsQuery(
    long Offset = 0,
    long Limit = 64,
    string? Previous = null) : IQuery<List<Focus>>;

internal sealed class WorkingContextsHandler(
    ConversationAttention ledger) : IQueryHandler<WorkingContextsQuery, List<Focus>>
{
    /// <inheritdoc />
    public Result<List<Focus>> Handle(
        WorkingContextsQuery request,
        CancellationToken cancellation) =>
        Result<List<Focus>>.Success(
            ledger.WorkingContexts(request.Offset, request.Limit, request.Previous));
}
