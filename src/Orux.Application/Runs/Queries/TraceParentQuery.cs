namespace Orux.Application.Runs.Queries;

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
    IInvocationReader invocationData)
{
    internal InvocationOrigin Read(TraceParentQuery message)
    {
        string run = message.Run;
        return
            invocationData.TraceParent(run).Select(r => new InvocationOrigin(
            r.Root,
            r.Parent,
            r.Visit,
            r.Depth,
            r.TraceSpan)).SingleOrDefault()
            ?? new(run);
    }
}

/// <summary>Dispatches TraceParent requests.</summary>
public static class TraceParentQueryExtensions
{
    /// <summary>Reads the TraceParent projection.</summary>
    public static InvocationOrigin TraceParent(this IQueryBus queries, string run) =>
        queries.Get<TraceParentQuery, InvocationOrigin>(new(run)).Require();
}
