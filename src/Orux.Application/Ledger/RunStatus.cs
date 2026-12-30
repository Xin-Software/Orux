namespace Orux.Application.Ledger;

internal sealed class RunStatus(
    IQueryBus queries)
{
    /// <summary>Checks whether the run or a descendant has an uncertain outcome.</summary>
    internal bool Ambiguous(string run) =>
        queries.Get<AmbiguousQuery, bool>(new AmbiguousQuery(run)).Require();
}
