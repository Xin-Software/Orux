using Orux.Application;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class WorkflowCalls
{
    /// <summary>Checks whether the parent visit has an armed call to consume.</summary>
    public bool Waiting(string parent, string visit) =>
        writer.Queries.Get<WaitingQuery, bool>(
            new WaitingQuery(parent, visit)).Value;

    /// <summary>Checks for a child call matching the parent visit and bookmark.</summary>
    public bool MatchesBookmark(string parent, string visit, string bookmark) =>
        writer.Queries.Get<MatchesBookmarkQuery, bool>(
            new MatchesBookmarkQuery(parent, visit, bookmark)).Value;

    /// <summary>Checks whether a waiting parent has settled child calls.</summary>
    public bool Ready(string parent, string visit) =>
        writer.Queries.Get<ReadyQuery, bool>(
            new ReadyQuery(parent, visit)).Value;

    /// <summary>Consumes the settled child results for the parent visit.</summary>
    public IReadOnlyList<Invocation> Consume(string parent, string visit) =>
        writer.Commands.Send<ConsumeCommand, List<Invocation>>(
            new ConsumeCommand(parent, visit)).Value;
}

internal sealed record WaitingQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class WaitingHandler(SqliteWriteContext writer)
    : QueryHandler<WaitingQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(WaitingQuery message)
    {
        lock (writer.Sync)
            return writer.Execution.Invocations.ReadWaiting(message.Parent, message.Visit) != null;
    }
}

internal sealed record MatchesBookmarkQuery(
    string Parent,
    string Visit,
    string Bookmark)
    : IQuery<bool>;

internal sealed class MatchesBookmarkHandler(
    SqliteWriteContext writer,
    WorkflowCalls ledger)
    : QueryHandler<MatchesBookmarkQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(MatchesBookmarkQuery message)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        lock (writer.Sync)
            return !ledger.Waiting(parent, visit)
                ? writer.Execution.Invocations.ReadMatchesBookmarkParent(
                    parent,
                    visit,
                    message.Bookmark) ==
                    null
                : writer.Execution.Invocations.ReadMatchesBookmark(
                    parent,
                    visit,
                    message.Bookmark) != null;
    }
}

internal sealed record ReadyQuery(string Parent, string Visit)
    : IQuery<bool>;

internal sealed class ReadyHandler(
    SqliteWriteContext writer,
    WorkflowCalls ledger)
    : QueryHandler<ReadyQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(ReadyQuery message)
    {
        lock (writer.Sync)
            return ledger.Waiting(message.Parent, message.Visit)
                && writer.Execution.Invocations.Ready(message.Parent, message.Visit) == null;
    }
}

internal sealed record ConsumeCommand(string Parent, string Visit)
    : ICommand<List<Invocation>>;

internal sealed class ConsumeHandler(
    SqliteWriteContext writer,
    WorkflowCalls ledger)
    : CommandHandler<ConsumeCommand, List<Invocation>>
{
    /// <inheritdoc />
    protected override List<Invocation> Execute(ConsumeCommand message)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        if (!ledger.Ready(parent, visit))
            throw new InvalidOperationException("call_not_ready");
        List<Invocation> receipts = writer.Queries.Get<ReadInvocationsQuery, List<Invocation>>(
            new ReadInvocationsQuery(
                parent,
                visit,
                Bookmark: null,
                After: null,
                Limit: null)).Value;
        foreach (Invocation receipt in receipts)
        {
            if (receipt.State is ("completed" or "failed") && !ledger.InvocationPolicyCurrent(
                receipt.Child))
                throw new InvalidOperationException("call_authority_changed");
            writer.Changed(parent);
        }
        writer.Execution.Invocations.UpdateConsume(parent, visit);
        List<Invocation> settled = ledger.ReconcileCalls(
            parent,
            visit,
            receipts.Where(r => r.Child != r.Root).ToList());
        return receipts.Select(
            r => r.Child == r.Root ? ledger.AdmissionReceipt(r)
                : settled.Single(s => s.Child == r.Child)).ToList();
    }
}
