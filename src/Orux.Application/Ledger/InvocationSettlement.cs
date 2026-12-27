using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class WorkflowCalls
{
    /// <summary>Checks whether the parent visit has an armed call to consume.</summary>
    public bool Waiting(string parent, string visit) =>
        writer.Queries.Get<WaitingQuery, bool>(
            new WaitingQuery(parent, visit)).Require();

    /// <summary>Checks for a child call matching the parent visit and bookmark.</summary>
    public bool MatchesBookmark(string parent, string visit, string bookmark) =>
        writer.Queries.Get<MatchesBookmarkQuery, bool>(
            new MatchesBookmarkQuery(parent, visit, bookmark)).Require();

    /// <summary>Checks whether a waiting parent has settled child calls.</summary>
    public bool Ready(string parent, string visit) =>
        writer.Queries.Get<ReadyQuery, bool>(
            new ReadyQuery(parent, visit)).Require();

    /// <summary>Consumes the settled child results for the parent visit.</summary>
    public IReadOnlyList<Invocation> Consume(string parent, string visit) =>
        writer.Commands.Send<ConsumeCommand, List<Invocation>>(
            new ConsumeCommand(parent, visit)).Require();
}
