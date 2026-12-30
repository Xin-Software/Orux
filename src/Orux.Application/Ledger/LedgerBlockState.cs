using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerBlockState :
    ICheckpoints,
    IBlockState
{
    private readonly IExecutionChanges executionChanges;
    private readonly ICommandBus commands;
    private readonly IExecutionStore executionData;
    private readonly IQueryBus queries;
    private readonly Catalog Catalog;
    private readonly Func<LedgerExecutionRecords> getRecords;
    private readonly LedgerSessions Sessions;
    private readonly LedgerToolOperations Tools;
    private readonly EvidencePolicy evidencePolicy;

    internal LedgerBlockState(
        IExecutionChanges executionChanges,
        ICommandBus commands,
        IExecutionStore executionData,
        IQueryBus queries,
        Catalog Catalog,
        Func<LedgerExecutionRecords> getRecords,
        LedgerSessions Sessions,
        LedgerToolOperations Tools,
        EvidencePolicy evidencePolicy)
    {
        this.executionChanges = executionChanges;
        this.commands = commands;
        this.executionData = executionData;
        this.queries = queries;
        this.Catalog = Catalog;
        this.getRecords = getRecords;
        this.Sessions = Sessions;
        this.Tools = Tools;
        this.evidencePolicy = evidencePolicy;
    }

    internal LedgerExecutionRecords Records => getRecords();
}
