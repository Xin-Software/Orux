using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record TraceParentQuery(string Run)
    : IQuery<InvocationOrigin>;

internal sealed class TraceParentHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<TraceParentQuery, InvocationOrigin>
{
    /// <inheritdoc />
    public Result<InvocationOrigin> Handle(TraceParentQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
            return Result<InvocationOrigin>.Success(
                executionReader.TraceParent(run).Select(r => new InvocationOrigin(
                r.Root,
                r.Parent,
                r.Visit,
                r.Depth,
                r.TraceSpan)).SingleOrDefault()
                ?? new(run));
    }
}
