using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record TraceParentQuery(string Run)
    : IQuery<InvocationOrigin>;

internal sealed class TraceParentHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : IQueryHandler<TraceParentQuery, InvocationOrigin>
{
    /// <inheritdoc />
    public Result<InvocationOrigin> Handle(TraceParentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (writer.Sync)
            return Result<InvocationOrigin>.Success(
                executionTables.Invocations.TraceParent(run).Select(r => new InvocationOrigin(
                r.Root,
                r.Parent,
                r.Visit,
                r.Depth,
                r.TraceSpan)).SingleOrDefault()
                ?? new(run));
    }
}
