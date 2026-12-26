
namespace Orux.Persistence.Sqlite;

internal sealed class BrainComposition
{
    internal BrainPolicy Policy { get; }
    internal BrainProfiles Profiles { get; }
    internal BrainGuidance Guidance { get; }
    internal BrainConfiguration Configuration { get; }
    internal BrainSetup Setup { get; }
    internal BrainInbox Inbox { get; }
    internal MemoryRecall RecallQueries { get; }
    internal ResourceQueries Resources { get; }
    internal DecisionJournal Journal { get; }
    internal DispositionCommands Disposition { get; }
    internal BrainStimulus Stimuli { get; }
    internal BrainAdmission AdmissionQueue { get; }
    internal Settlement Settlement { get; }
    internal BrainCycle BrainCycle { get; }
    internal BrainDispatch DispatchQueue { get; }
    internal DelegatedTasks DelegatedTasks { get; }
    internal Commitments Commitments { get; }

    internal BrainComposition(
        ExecutionComposition runtime,
        SqliteWriteContext writer)
    {
        Policy = new(
            runtime.Catalog);
        Profiles = new(
            writer,
            runtime.Calls,
            runtime.Catalog,
            runtime.Runs,
            runtime.Tools);
        Guidance = new(
            writer,
            runtime.Calls,
            runtime.Catalog,
            runtime.Limits,
            runtime.Accounting,
            Profiles);
        Configuration = new(
            writer,
            runtime.Catalog,
            runtime.Definitions,
            runtime.Discovery,
            runtime.Runs,
            runtime.Sessions,
            Policy,
            Profiles);
        Setup = new(
            writer,
            runtime.Attention,
            runtime.Discovery,
            runtime.Effort);
        Inbox = new(
            writer,
            runtime.Access,
            runtime.Attention,
            runtime.Budget,
            runtime.Catalog,
            runtime.Runs);
        RecallQueries = new(
            runtime.Documents);
        Resources = new(
            writer,
            runtime.Budget,
            runtime.Discovery,
            runtime.Effort,
            runtime.Records,
            runtime.Accounting);
        Journal = new(
            writer,
            runtime.Catalog,
            runtime.Runs,
            runtime.Sessions,
            runtime.ExecutionRecovery,
            () => runtime.Brain.Commitments,
            runtime.Learning.Procedures,
            Inbox);
        Disposition = new(
            writer,
            runtime.Attention,
            runtime.Conversation,
            runtime.Discovery,
            runtime.Learning.Procedures,
            Journal);
        Stimuli = new(
            writer,
            runtime.Attention,
            runtime.Calls,
            runtime.Documents,
            runtime.Memory,
            () => runtime.Brain.Commitments,
            runtime.Learning.Beliefs,
            runtime.Learning.Personal);
        AdmissionQueue = new(
            writer,
            runtime.Access,
            runtime.Budget,
            runtime.Discovery,
            runtime.Limits,
            runtime.Accounting,
            runtime.Learning.Reviews,
            Stimuli,
            runtime.Runs);
        Settlement = new(
            writer,
            runtime.Runs,
            runtime.Learning.Procedures,
            runtime.Learning.Beliefs,
            runtime.Access,
            Disposition,
            Journal,
            runtime.Tools,
            runtime.Limits);
        BrainCycle = new(
            writer,
            Settlement,
            AdmissionQueue,
            runtime.Attention);
        DispatchQueue = new(
            runtime.Catalog,
            runtime.Discovery,
            Settlement,
            BrainCycle);
        DelegatedTasks = new(
            writer,
            runtime.Catalog,
            Profiles,
            runtime.Learning.Procedures,
            runtime.Access,
            runtime.Calls);
        Commitments = new(
            writer,
            runtime.Catalog,
            runtime.Learning.Activation,
            Profiles,
            runtime.Attention,
            runtime.Learning.Experiments,
            runtime.Runs);
    }
}
