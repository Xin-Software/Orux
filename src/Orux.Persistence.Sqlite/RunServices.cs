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
    internal BrainPolicy Policy { get; }
    internal BrainProfiles Profiles { get; }
    internal BrainGuidance Guidance { get; }
    internal BrainConfiguration Configuration { get; }
    internal BrainSetup Setup { get; }
    internal BrainInbox Inbox { get; }
    internal ActivationQueries Activation { get; }
    internal MemoryRecall RecallQueries { get; }
    internal ResourceQueries Resources { get; }
    internal DecisionJournal Journal { get; }
    internal DispositionCommands Disposition { get; }
    internal BrainStimulus Stimuli { get; }
    internal BrainAdmission AdmissionQueue { get; }
    internal BrainDispatch DispatchQueue { get; }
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
        () => Policy,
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
        () => Profiles,
        () => Calls,
        Catalog,
        () => Runs,
        () => Tools,
        checkouts);

    private ToolCommands CreateTools() => new(
        writer,
        Access,
        () => Profiles,
        () => Guidance,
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
        () => Profiles,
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
        () => Profiles,
        () => AdmissionQueue,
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
        () => Profiles,
        () => Activation,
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
        () => Profiles,
        () => Activation,
        () => RecallQueries,
        Catalog,
        () => Discovery,
        Documents,
        Effort,
        () => Learning);

    private AttentionCommands CreateAttention() => new(
        writer,
        () => Journal,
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
        () => Configuration,
        () => Resources,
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
        () => Activation,
        () => Journal,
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

    private BrainPolicy CreatePolicy() => new(
        Catalog);

    private BrainProfiles CreateProfiles() => new(
        writer,
        Calls,
        Catalog,
        Runs,
        Tools);

    private BrainGuidance CreateGuidance() => new(
        writer,
        Calls,
        Catalog,
        Limits,
        accounting,
        Profiles);

    private BrainConfiguration CreateConfiguration() => new(
        writer,
        Catalog,
        Definitions,
        Discovery,
        Runs,
        Sessions,
        Policy,
        Profiles);

    private BrainSetup CreateSetup() => new(
        writer,
        Attention,
        Discovery,
        Effort);

    private BrainInbox CreateInbox() => new(
        writer,
        Access,
        Attention,
        Budget,
        Catalog,
        Runs);

    private ActivationQueries CreateActivation() => new(
        writer,
        Learning);

    private MemoryRecall CreateRecallQueries() => new(
        Documents);

    private ResourceQueries CreateResources() => new(
        writer,
        Budget,
        Discovery,
        Effort,
        Records,
        accounting);

    private DecisionJournal CreateJournal() => new(
        writer,
        Catalog,
        Runs,
        Sessions,
        ExecutionRecovery,
        () => Commitments,
        Learning,
        Inbox);

    private DispositionCommands CreateDisposition() => new(
        writer,
        Attention,
        Conversation,
        Discovery,
        Learning,
        Journal);

    private BrainStimulus CreateStimuli() => new(
        writer,
        Attention,
        Calls,
        Documents,
        Memory,
        () => Commitments,
        Learning);

    private BrainAdmission CreateAdmissionQueue() => new(
        writer,
        Access,
        Budget,
        Discovery,
        Limits,
        accounting,
        Learning,
        Stimuli,
        Runs);

    private BrainDispatch CreateDispatchQueue() => new(
        Catalog,
        Discovery,
        () => Settlement,
        () => BrainCycle);

    private bool CurrentInvocation(string run) => Calls.InvocationPolicyCurrent(run);

    private void CheckPublication(ManagedPublication publication, DefinitionFile file) =>
        Learning.CheckPublication(publication, file);

    private void CommitProcedure(DefinitionFile file) => Learning.CommitProcedure(file);
}
