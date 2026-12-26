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
    internal BeliefCommands Beliefs { get; }
    internal ReferenceCommands ResearchQueries { get; }
    internal EvidenceQueries EvidenceQueries { get; }
    internal ExperimentCommands Experiments { get; }
    internal ReviewQueue Reviews { get; }
    internal LearningChanges Changes { get; }
    internal ProcedureCommands Procedures { get; }
    internal PersonalLearning Personal { get; }
    internal PublicationQueries Publications { get; }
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
        () => EvidenceQueries,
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
        () => Procedures,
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
        () => Personal,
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
        () => Beliefs,
        () => Changes,
        () => Personal);

    private AttentionCommands CreateAttention() => new(
        writer,
        () => Journal,
        Catalog,
        Conversation,
        () => Discovery,
        () => Changes,
        () => Procedures,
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
        () => EvidenceQueries,
        () => Experiments,
        () => Personal,
        Memory,
        Runs,
        Sessions,
        accounting);

    private BeliefCommands CreateBeliefs() => new(
        writer,
        Catalog,
        Runs);

    private ReferenceCommands CreateResearchQueries() => new(
        writer,
        Catalog,
        Documents);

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

    private MemoryRecall CreateRecallQueries() => new(
        Documents);

    private ResourceQueries CreateResources() => new(
        writer,
        Budget,
        Discovery,
        Effort,
        Records,
        accounting);

    private EvidenceQueries CreateEvidenceQueries() => new(
        writer,
        Calls,
        Catalog,
        Discovery,
        Records,
        Runs,
        captureEvidence,
        () => Activation);

    private ExperimentCommands CreateExperiments() => new(
        writer,
        Catalog,
        Discovery,
        () => Commitments);

    private ReviewQueue CreateReviews() => new(
        writer,
        Experiments);

    private ActivationQueries CreateActivation() => new(
        writer,
        Experiments);

    private LearningChanges CreateChanges() => new(
        writer,
        Attention,
        Discovery,
        Documents,
        Effort,
        Memory,
        Activation);

    private PersonalLearning CreatePersonal() => new(
        writer,
        Discovery,
        Documents,
        Effort,
        ResearchQueries,
        Changes,
        Activation);

    private ProcedureCommands CreateProcedures() => new(
        writer,
        Access,
        Catalog,
        Definitions,
        Activation,
        () => Journal);

    private PublicationQueries CreatePublications() => new(
        writer,
        Access,
        Catalog,
        Procedures);

    private DecisionJournal CreateJournal() => new(
        writer,
        Catalog,
        Runs,
        Sessions,
        ExecutionRecovery,
        () => Commitments,
        Procedures,
        Inbox);

    private DispositionCommands CreateDisposition() => new(
        writer,
        Attention,
        Conversation,
        Discovery,
        Procedures,
        Journal);

    private BrainStimulus CreateStimuli() => new(
        writer,
        Attention,
        Calls,
        Documents,
        Memory,
        () => Commitments,
        Beliefs,
        Personal);

    private BrainAdmission CreateAdmissionQueue() => new(
        writer,
        Access,
        Budget,
        Discovery,
        Limits,
        accounting,
        Reviews,
        Stimuli,
        Runs);

    private BrainDispatch CreateDispatchQueue() => new(
        Catalog,
        Discovery,
        () => Settlement,
        () => BrainCycle);

    private bool CurrentInvocation(string run) => Calls.InvocationPolicyCurrent(run);

    private void CheckPublication(ManagedPublication publication, DefinitionFile file) =>
        Publications.CheckPublication(publication, file);

    private void CommitProcedure(DefinitionFile file) => Procedures.CommitProcedure(file);
}
