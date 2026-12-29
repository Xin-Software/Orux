using Orux.Core;

namespace Orux.Application.DocumentQueries;

/// <summary>Requests find notes data.</summary>
public sealed record FindNotesQuery(
    GrantCaller? Grant,
    FindMemories Query)
    : IQuery<MemoryPage>;

internal sealed class FindNotesHandler(
    IMemoryReader memoryReader,
    IGrantReader grants)
    : ISyncQueryHandler<FindNotesQuery, MemoryPage>
{
    /// <inheritdoc />
    public Result<MemoryPage> Handle(FindNotesQuery message, CancellationToken cancellation)
    {
        FindMemories query = message.Query;
        // Authorization at the transport records the audit. Recheck without a second audit.
        if (message.Grant != null)
            GrantAuthority.RequireScope(
                grants, message.Grant.Grant, "memory/search", query.Run);
        return Result<MemoryPage>.Success(
            memoryReader.Search("local", query.Text, query.Run, query.Offset));
    }
}
