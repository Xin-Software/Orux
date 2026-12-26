using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    internal BudgetQueries Budget { get; }
    internal GrantCommands Access { get; }
    internal DocumentQueries Documents { get; }
    internal SessionCommands Sessions { get; }
    internal ToolCommands Tools { get; }
    internal BlockCommands Blocks { get; }
    internal ExecutionQueries Records { get; }
    internal EventCommands Events { get; }
    internal WorkflowCalls Calls { get; }
    internal RunCommands Runs { get; }
    internal EffortQueries Effort { get; }
    internal MemoryQueries Memory { get; }
    internal AttentionCommands Attention { get; }
    internal DiscoveryCommands Discovery { get; }
    internal LearningCommands Learning { get; }
    internal BrainOperations Brain { get; }
    internal Commitments Commitments { get; }
    internal DelegatedTasks DelegatedTasks { get; }
    internal ExecutionRecovery ExecutionRecovery { get; }
    internal ExecutionLifecycle ExecutionLifecycle { get; }
    internal Settlement Settlement { get; }
    internal BrainCycle BrainCycle { get; }

    private BudgetQueries CreateBudget() => new(
        writer,
        Catalog,
        Limits,
        accounting);

    private GrantCommands CreateAccess() => new(
        writer,
        () => Brain,
        Catalog,
        () => Tools);

    private DocumentQueries CreateDocuments() => new(
        writer,
        Access,
        () => Commitments,
        Catalog);

    private SessionCommands CreateSessions() => new(
        writer,
        Active,
        () => Blocks,
        () => Brain,
        () => Calls,
        Catalog,
        () => Runs,
        () => Tools,
        checkouts);

    private ToolCommands CreateTools() => new(
        writer,
        Access,
        () => Brain,
        Budget,
        () => Calls,
        Catalog,
        Documents,
        () => Learning,
        Limits,
        () => Runs,
        Sessions,
        captureEvidence,
        checkouts,
        () => Commitments,
        () => DelegatedTasks);

    private BlockCommands CreateBlocks() => new(
        writer,
        Active,
        () => Calls,
        Catalog,
        () => Records,
        () => Runs,
        Sessions,
        Tools,
        captureEvidence);

    private ExecutionQueries CreateRecords() => new(
        writer,
        Blocks,
        () => Calls,
        Catalog,
        Limits,
        () => Runs,
        accounting);

    private EventCommands CreateEvents() => new(
        writer,
        () => Runs);

    private WorkflowCalls CreateCalls() => new(
        writer,
        Access,
        () => Attention,
        Blocks,
        () => Brain,
        Budget,
        Catalog,
        () => Learning,
        Limits,
        () => Runs,
        Sessions,
        Tools,
        accounting,
        checkouts);

    private RunCommands CreateRuns() => new(
        writer,
        Access,
        Active,
        Blocks,
        () => Brain,
        Budget,
        Calls,
        Catalog,
        () => Discovery,
        () => Effort,
        Events,
        Limits,
        Records,
        Sessions,
        Tools,
        accounting,
        checkouts,
        ExecutionRecovery,
        () => ExecutionLifecycle);

    private EffortQueries CreateEffort() => new(
        writer,
        () => Brain,
        Calls,
        Catalog,
        () => Discovery,
        Documents,
        () => Learning,
        Limits,
        () => Memory,
        accounting);

    private MemoryQueries CreateMemory() => new(
        writer,
        Access,
        () => Brain,
        Catalog,
        () => Discovery,
        Documents,
        Effort,
        () => Learning);

    private AttentionCommands CreateAttention() => new(
        writer,
        () => Brain,
        Catalog,
        Conversation,
        () => Discovery,
        () => Learning,
        Limits,
        Memory);

    private DiscoveryCommands CreateDiscovery() => new(
        writer,
        () => Commitments,
        Attention,
        () => Brain,
        Budget,
        Catalog,
        Conversation,
        Documents,
        Effort,
        () => Learning,
        Memory,
        Runs,
        Sessions,
        accounting);

    private LearningCommands CreateLearning() => new(
        writer,
        Access,
        Attention,
        () => Brain,
        Calls,
        Catalog,
        Definitions,
        Discovery,
        Documents,
        Effort,
        Memory,
        Records,
        Runs,
        captureEvidence,
        () => Commitments);

    private BrainOperations CreateBrain() => new(
        writer,
        Access,
        Attention,
        Budget,
        Calls,
        Catalog,
        Conversation,
        Definitions,
        Discovery,
        Documents,
        Effort,
        Learning,
        Limits,
        Memory,
        Records,
        Runs,
        Sessions,
        Tools,
        accounting,
        ExecutionRecovery,
        () => Settlement,
        () => BrainCycle,
        () => Commitments);

    private bool CurrentInvocation(string run) => Calls.InvocationPolicyCurrent(run);

    private void CheckPublication(ManagedPublication publication, DefinitionFile file) =>
        Learning.CheckPublication(publication, file);

    private void CommitProcedure(DefinitionFile file) => Learning.CommitProcedure(file);
}
