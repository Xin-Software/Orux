namespace Orux.Application.BrainQueries;

/// <summary>Requests subject count data.</summary>
public sealed record SubjectCountQuery()
    : IQuery<long>;

internal sealed class SubjectCountHandler(
    IConversationReader conversationReader,
    ILedgerReader ledgerReader)
    : IQueryHandler<SubjectCountQuery, long>
{
    /// <inheritdoc />
    public Result<long> Handle(SubjectCountQuery message, CancellationToken cancellation)
    {
        lock (ledgerReader.Sync)
            return Result<long>.Success((long)conversationReader.ReadSubjectCount()!);
    }
}
