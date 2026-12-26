using Orux.Core;

namespace Orux.Persistence.Sqlite;

// Only composition code receives this graph. Runtime handlers receive their own dependencies.
internal sealed class ExecutionComposition
{
    internal SqliteRunStore RunStore { get; }
    private readonly RunReader reader;
    private readonly SessionCheckouts checkouts;
    private readonly ActiveRunRegistry Active;
    private readonly SqliteWriteContext writer;
    private readonly bool captureEvidence;
    internal Catalog Catalog { get; }
    internal ExecutionLimits Limits { get; }
    internal SqliteAccounting Accounting { get; }
    internal IWorkflowDefinitions Definitions { get; }
    internal SqliteConversation Conversation { get; }
    internal LearningComposition Learning { get; }
    internal BrainComposition Brain { get; }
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
    internal ExecutionRecovery ExecutionRecovery { get; }
    internal ExecutionLifecycle ExecutionLifecycle { get; }

    internal ExecutionComposition(
        SqliteWriteContext writer,
        Catalog catalog,
        ExecutionLimits limits,
        ActiveRunRegistry active,
        bool captureEvidence,
        TimeProvider clock)
    {
        this.writer = writer;
        this.captureEvidence = captureEvidence;
        Catalog = catalog;
        Limits = limits;
        Active = active;
        checkouts = new(writer);
        reader = new(writer, checkouts);
        Accounting = new(writer, limits, CurrentInvocation, catalog, captureEvidence, clock);
        Definitions = LearningComposition.CreateDefinitions(writer, this);
        Conversation = new(writer, catalog);
        ExecutionRecovery = new(writer, limits, Accounting);
        // Deferred dependencies are only used after all three constructors return.
        Budget = CreateBudget();
        Access = CreateAccess();
        Documents = CreateDocuments();
        Sessions = CreateSessions();
        Tools = CreateTools();
        Blocks = CreateBlocks();
        Records = CreateRecords();
        Events = CreateEvents();
        Calls = CreateCalls();
        Runs = CreateRuns();
        Effort = CreateEffort();
        Memory = CreateMemory();
        Attention = CreateAttention();
        Discovery = CreateDiscovery();
        ExecutionLifecycle = CreateExecutionLifecycle();
        Learning = new(this, writer, captureEvidence);
        Brain = new(this, writer);
        RunStore = new(
            writer,
            reader,
            Catalog,
            Access,
            Effort,
            Brain.AdmissionQueue,
            checkouts,
            Tools,
            Sessions,
            Brain.Profiles,
            Runs.Wake);
    }

    private BudgetQueries CreateBudget() => new(
        writer,
        Catalog,
        Limits,
        Accounting);

    private GrantCommands CreateAccess() => new(
        writer,
        () => Brain.Policy,
        Catalog,
        () => Tools);

    private DocumentQueries CreateDocuments() => new(
        writer,
        Access,
        () => Brain.Commitments,
        Catalog);

    private SessionCommands CreateSessions() => new(
        writer,
        Active,
        () => Blocks,
        () => Brain.Profiles,
        () => Calls,
        Catalog,
        () => Runs,
        () => Tools,
        checkouts);

    private ToolCommands CreateTools() => new(
        writer,
        Access,
        () => Brain.Profiles,
        () => Brain.Guidance,
        Budget,
        () => Calls,
        Catalog,
        Documents,
        () => Learning.EvidenceQueries,
        Limits,
        () => Runs,
        Sessions,
        captureEvidence,
        checkouts,
        () => Brain.Commitments,
        () => Brain.DelegatedTasks);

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
        Accounting);

    private EventCommands CreateEvents() => new(
        writer,
        () => Runs);

    private WorkflowCalls CreateCalls() => new(
        () => RunStore,
        writer,
        Access,
        () => Attention,
        Blocks,
        () => Brain.Profiles,
        Budget,
        Catalog,
        () => Learning.Procedures,
        Limits,
        () => Runs,
        Sessions,
        Tools,
        Accounting,
        checkouts);

    private RunCommands CreateRuns() => new(
        writer,
        reader,
        Active,
        Blocks,
        Budget,
        Calls,
        Catalog,
        () => Discovery,
        Events,
        Limits,
        Records,
        Sessions,
        Tools,
        Accounting,
        ExecutionRecovery,
        () => ExecutionLifecycle);

    private EffortQueries CreateEffort() => new(
        writer,
        () => Brain.Profiles,
        () => Learning.Activation,
        Calls,
        Catalog,
        () => Discovery,
        Documents,
        () => Learning.Personal,
        Limits,
        () => Memory,
        Accounting);

    private MemoryQueries CreateMemory() => new(
        writer,
        Access,
        () => Brain.Profiles,
        () => Learning.Activation,
        () => Brain.RecallQueries,
        Catalog,
        () => Discovery,
        Documents,
        Effort,
        () => Learning.Beliefs,
        () => Learning.Changes,
        () => Learning.Personal);

    private AttentionCommands CreateAttention() => new(
        writer,
        () => Brain.Journal,
        Catalog,
        Conversation,
        () => Discovery,
        () => Learning.Changes,
        () => Learning.Procedures,
        Limits,
        Memory);

    private DiscoveryCommands CreateDiscovery() => new(
        writer,
        () => Brain.Commitments,
        Attention,
        () => Brain.Configuration,
        () => Brain.Resources,
        Budget,
        Catalog,
        Conversation,
        Documents,
        Effort,
        () => Learning.EvidenceQueries,
        () => Learning.Experiments,
        () => Learning.Personal,
        Memory,
        Runs,
        Sessions,
        Accounting);

    private ExecutionLifecycle CreateExecutionLifecycle() => new(
        writer,
        ExecutionRecovery,
        Catalog,
        Active,
        Runs,
        Tools,
        Calls,
        Sessions);

    private bool CurrentInvocation(string run) => Calls.InvocationPolicyCurrent(run);
}
