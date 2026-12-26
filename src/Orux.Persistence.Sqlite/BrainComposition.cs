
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
    internal ResourceAccounting Resources { get; }
    internal DecisionJournal Journal { get; }
    internal BrainDispositionStore Disposition { get; }
    internal BrainStimulus Stimuli { get; }
    internal BrainAdmission AdmissionQueue { get; }
    internal Settlement Settlement { get; }
    internal BrainCycle BrainCycle { get; }
    internal BrainDispatch DispatchQueue { get; }
    internal DelegatedTasks DelegatedTasks { get; }
    internal PromiseLedger PromiseLedger { get; }

    internal BrainComposition(
        ExecutionComposition runtime,
        SqliteWriteContext writer)
    {
        Policy = new(
            runtime.Catalog);
        Profiles = new(
            writer,
            runtime.Calls,
            runtime.Catalog);
        Guidance = new(
            writer,
            runtime.Calls,
            runtime.Limits);
        Configuration = new(
            writer,
            runtime.Catalog,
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
            runtime.Catalog);
        RecallQueries = new(
            runtime.Documents);
        Resources = new(
            writer,
            runtime.Budget,
            runtime.Effort,
            runtime.Records,
            runtime.Accounting);
        Journal = new(
            writer,
            runtime.Catalog,
            runtime.Runs,
            runtime.Sessions,
            runtime.ExecutionRecovery,
            () => runtime.Brain.PromiseLedger,
            runtime.Learning.Procedures,
            Inbox);
        Disposition = new(
            writer);
        Stimuli = new(
            writer,
            runtime.Attention,
            runtime.Calls,
            runtime.Documents,
            runtime.Memory,
            () => runtime.Brain.PromiseLedger,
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
            Journal,
            runtime.Tools,
            runtime.Limits);
        BrainCycle = new(
            writer,
            Settlement,
            AdmissionQueue);
        DispatchQueue = new(
            runtime.Catalog,
            runtime.Discovery,
            writer,
            BrainCycle);
        DelegatedTasks = new(
            writer,
            runtime.Catalog,
            Profiles,
            runtime.Learning.Procedures,
            runtime.Calls);
        PromiseLedger = new(
            writer,
            runtime.Catalog,
            Profiles,
            runtime.Attention);
    }
}
