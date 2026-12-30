using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class InvocationHistory(
    IQueryBus queries)
{
    /// <summary>Returns the invocation origin and root for a run.</summary>
    internal InvocationOrigin TraceParent(string run) =>
        queries.Get<TraceParentQuery, InvocationOrigin>(
            new TraceParentQuery(run)).Require();

    /// <summary>Pages through the child invocations of a run.</summary>
    internal RecordPage<Invocation> ChildInvocations(
        string owner,
        string parent,
        string? after = null,
        int limit = 50) =>
        queries.Get<ChildInvocationsQuery, RecordPage<Invocation>>(
            new ChildInvocationsQuery(owner, parent, after, limit)).Require();
}
