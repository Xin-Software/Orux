using Orux.Core;

namespace Orux.Persistence.Sqlite;

// Only composition code receives this graph. Runtime handlers receive their own dependencies.
internal sealed class ExecutionComposition
{
    internal SqliteRunStore RunStore { get; }
    internal readonly SessionCheckouts checkouts;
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
    internal BudgetPolicy Budget { get; }
    internal GrantAuthority Access { get; }
    internal DocumentLibrary Documents { get; }
    internal SqliteSessions Sessions { get; }
    internal SqliteToolOperations Tools { get; }
    internal SqliteBlockState Blocks { get; }
    internal SqliteExecutionRecords Records { get; }
    internal EventIngressStore Events { get; }
    internal WorkflowCalls Calls { get; }
    internal SqliteRunLifecycle Runs { get; }
    internal EffortHistory Effort { get; }
    internal MemoryRecallIndex Memory { get; }
    internal ConversationAttention Attention { get; }
    internal DiscoveryCycle Discovery { get; }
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
        Accounting = new(writer, limits, CurrentInvocation, catalog, captureEvidence, clock);
        Definitions = LearningComposition.CreateDefinitions(writer, this);
        Conversation = new(writer, catalog);
        ExecutionRecovery = new(
            writer);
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

    private BudgetPolicy CreateBudget() => new(
        writer,
        Catalog,
        Limits,
        Accounting);

    private GrantAuthority CreateAccess() => new(
        writer,
        () => Brain.Policy,
        Catalog,
        () => Tools);

    private DocumentLibrary CreateDocuments() => new(
        writer,
        Catalog);

    private SqliteSessions CreateSessions() => new(
        writer,
        Active,
        () => Blocks,
        () => Brain.Profiles,
        () => Calls,
        Catalog,
        () => Runs,
        () => Tools,
        checkouts);

    private SqliteToolOperations CreateTools() => new(
        writer,
        () => Brain.Profiles,
        () => Brain.Guidance,
        Budget,
        () => Calls,
        Catalog,
        Documents,
        () => Learning.ReflectionEvidence,
        Limits,
        () => Runs,
        Sessions,
        checkouts,
        () => Brain.PromiseLedger,
        () => Brain.DelegatedTasks);

    private SqliteBlockState CreateBlocks() => new(
        writer,
        () => Calls,
        Catalog,
        () => Records,
        () => Runs,
        Sessions,
        Tools,
        captureEvidence);

    private SqliteExecutionRecords CreateRecords() => new(
        writer,
        Blocks,
        () => Calls,
        Catalog,
        Limits,
        () => Runs,
        Accounting);

    private EventIngressStore CreateEvents() => new(
        writer,
        () => Runs);

    private WorkflowCalls CreateCalls() => new(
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

    private SqliteRunLifecycle CreateRuns() => new(
        writer,
        Active,
        Calls,
        Catalog,
        () => Discovery,
        Events,
        Limits,
        Records,
        Sessions,
        Tools,
        () => ExecutionLifecycle);

    private EffortHistory CreateEffort() => new(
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

    private MemoryRecallIndex CreateMemory() => new(
        writer,
        () => Brain.Profiles,
        () => Learning.Activation,
        () => Brain.RecallQueries,
        Catalog,
        () => Discovery,
        Documents,
        () => Learning.Beliefs,
        () => Learning.Changes,
        () => Learning.Personal);

    private ConversationAttention CreateAttention() => new(
        writer,
        () => Brain.Journal,
        Catalog,
        Conversation,
        () => Discovery,
        () => Learning.Changes,
        () => Learning.Procedures,
        Limits,
        Memory);

    private DiscoveryCycle CreateDiscovery() => new(
        writer,
        () => Brain.PromiseLedger,
        Attention,
        () => Brain.Configuration,
        () => Brain.Resources,
        Budget,
        Catalog,
        Conversation,
        Documents,
        Effort,
        () => Learning.ReflectionEvidence,
        () => Learning.Experiments,
        () => Learning.Personal,
        Memory,
        Runs,
        Sessions,
        Accounting);

    private ExecutionLifecycle CreateExecutionLifecycle() => new(
        writer,
        Active,
        Runs,
        Calls,
        Sessions);

    private bool CurrentInvocation(string run) => Calls.InvocationPolicyCurrent(run);
}
