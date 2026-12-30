using Orux.Core;

namespace Orux.Application.RunQueries;

internal sealed record TraceParentQuery(string Run)
    : IQuery<InvocationOrigin>;

internal sealed class TraceParentHandler(InvocationOriginReader reader)
    : ISyncQueryHandler<TraceParentQuery, InvocationOrigin>
{
    /// <inheritdoc />
    public Result<InvocationOrigin> Handle(TraceParentQuery message, CancellationToken cancellation)
        => Result<InvocationOrigin>.Success(reader.Read(message));
}

internal sealed class InvocationOriginReader(
    IExecutionReader executionReader)
{
    internal InvocationOrigin Read(TraceParentQuery message)
    {
        string run = message.Run;
        return
            executionReader.TraceParent(run).Select(r => new InvocationOrigin(
            r.Root,
            r.Parent,
            r.Visit,
            r.Depth,
            r.TraceSpan)).SingleOrDefault()
            ?? new(run);
    }
}
