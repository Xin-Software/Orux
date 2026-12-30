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
    private readonly LedgerExecutionRecords Records;
    private readonly LedgerSessions Sessions;
    private readonly LedgerToolOperations Tools;
    private readonly EvidencePolicy evidencePolicy;
    private readonly ExecutionEvidence executionEvidence;

    internal LedgerBlockState(
        IExecutionChanges executionChanges,
        ICommandBus commands,
        IExecutionStore executionData,
        IQueryBus queries,
        Catalog Catalog,
        LedgerExecutionRecords Records,
        LedgerSessions Sessions,
        LedgerToolOperations Tools,
        EvidencePolicy evidencePolicy,
        ExecutionEvidence executionEvidence)
    {
        this.executionChanges = executionChanges;
        this.commands = commands;
        this.executionData = executionData;
        this.queries = queries;
        this.Catalog = Catalog;
        this.Records = Records;
        this.Sessions = Sessions;
        this.Tools = Tools;
        this.evidencePolicy = evidencePolicy;
        this.executionEvidence = executionEvidence;
    }
}
