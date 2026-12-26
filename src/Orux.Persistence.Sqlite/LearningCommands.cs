using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class LearningCommands(
    SqliteWriteContext writer,
    GrantCommands Access,
    AttentionCommands Attention,
    Func<ActivationQueries> getActivation,
    Func<DecisionJournal> getJournal,
    WorkflowCalls Calls,
    Catalog Catalog,
    IWorkflowDefinitions Definitions,
    DiscoveryCommands Discovery,
    DocumentQueries Documents,
    EffortQueries Effort,
    MemoryQueries Memory,
    ExecutionQueries Records,
    RunCommands Runs,
    bool captureEvidence,
    Func<Commitments> getCommitments)
{
    private ActivationQueries Activation => getActivation();
    private DecisionJournal Journal => getJournal();
    private Commitments Commitments => getCommitments();
}
