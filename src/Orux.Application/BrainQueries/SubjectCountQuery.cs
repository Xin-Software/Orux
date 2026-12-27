namespace Orux.Application.BrainQueries;

/// <summary>Requests subject count data.</summary>
public sealed record SubjectCountQuery()
    : IQuery<long>;

internal sealed class SubjectCountHandler(
    ConversationTables conversationTables,
    LedgerStorage writer)
    : IQueryHandler<SubjectCountQuery, long>
{
    /// <inheritdoc />
    public Result<long> Handle(SubjectCountQuery message, CancellationToken cancellation)
    {
        lock (writer.Sync)
            return Result<long>.Success((long)conversationTables.WorkingMemory.ReadSubjectCount()!);
    }
}
