using static Orux.Application.Ledger.LedgerToolOperations;
using Orux.Core;

namespace Orux.Application.ResourceQueries;

internal sealed record DemandResourceQuery(
    string Run,
    string Type,
    string Id)
    : IQuery<Unit>;

internal sealed class DemandResourceHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    Catalog Catalog,
    LedgerToolOperations ledger)
    : IQueryHandler<DemandResourceQuery, Unit>
{
    /// <inheritdoc />
    public Result<Unit> Handle(DemandResourceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            string owner = executionReader.GetOwnerById(run) as string
                ?? throw new InvalidOperationException("unknown_run");
            string key = message.Type + "/" + message.Id;
            (string Run, string Block, string Visit)? active = Catalog.CurrentBlock.Value;
            if (!ledger.Calls.InvocationPolicyCurrent(run) || !Catalog.Permits(owner, key)
                || ledger.ScopeDenies(run, "", key) || ActiveScopeDenies())
                throw Denied();
            if (message.Type == "provider" && !ledger.SnapshotPermits(run, message.Id))
                throw Denied();

            bool ActiveScopeDenies() =>
                active?.Run == run && ledger.ScopeDenies(run, active.Value.Block, key);
        }

        return Result<Unit>.Success(default);
    }
}
