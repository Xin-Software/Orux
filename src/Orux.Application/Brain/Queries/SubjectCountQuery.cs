namespace Orux.Application.Brain.Queries;

/// <summary>Requests subject count data.</summary>
public sealed record SubjectCountQuery()
    : IQuery<long>;

internal sealed class SubjectCountHandler(
    IConversationReader conversationReader)
    : ISyncQueryHandler<SubjectCountQuery, long>
{
    /// <inheritdoc />
    public Result<long> Handle(SubjectCountQuery message, CancellationToken cancellation)
    {
        return Result<long>.Success((long)conversationReader.SubjectCount()!);
    }
}
