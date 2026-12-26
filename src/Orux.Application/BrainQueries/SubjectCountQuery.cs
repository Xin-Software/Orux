namespace Orux.Application.BrainQueries;

internal sealed record SubjectCountQuery()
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
