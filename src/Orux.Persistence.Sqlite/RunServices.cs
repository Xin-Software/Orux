namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    // Only the composition code sees the coordinator. Each service receives its specific hooks.
    internal sealed class RunServices
    {
        internal Commitments Commitments { get; }
        internal DelegatedTasks DelegatedTasks { get; }
        internal BrainCycle BrainCycle { get; }
        internal Settlement Settlement { get; }
        internal ExecutionLifecycle ExecutionLifecycle { get; }
        internal ExecutionRecovery ExecutionRecovery { get; }

        internal RunServices(SqliteDatabase store)
        {
            ExecutionRecovery = new(
                store.writer,
                store.Limits,
                store.Records.HasOpenAttempt);
            ExecutionLifecycle = new(
                store.writer,
                ExecutionRecovery,
                store.Catalog,
                store.Active,
                store.Runs.Wake,
                run => store.Tools.ReleaseIfIdle(store.Calls.TraceParent(run).Root),
                store.Calls.NotifySubscribers,
                store.Calls.ValidOutput,
                store.Sessions.PublishContext);
            Settlement = new(
                store.writer,
                run => store.Runs.Get("local", run),
                store.Learning.PublishingProcedure,
                store.Access.GrantCurrent,
                store.Brain.RecoverDecision,
                store.Tools.AwaitAllowance,
                store.Learning.SaveCandidate,
                store.Brain.CommitDisposition,
                store.Limits);
            BrainCycle = new(
                store.writer,
                Settlement,
                store.Brain.RefreshBrainQueue,
                store.Attention.PinFocus,
                store.Brain.PrepareActivation);
            DelegatedTasks = new(
                store.writer,
                store.Catalog,
                () => store.Brain.RequireBrain().Active,
                store.Brain.CurrentProfile,
                store.Brain.RequireProfile,
                store.Learning.ProtectedWorkflow,
                version => store.Access.Audit(null, "brain/permit", version),
                store.Calls.AdmitTask);
            Commitments = new(
                store.writer,
                store.Catalog,
                run => store.Brain.Activation(run).Item,
                store.Brain.CommandProfile,
                store.Attention.CaptureSubject,
                store.Learning.FinishManualExperiment,
                store.Runs.Wake);
        }
    }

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
    private AttentionCommands ResolveAttention() => Attention;
    private BlockCommands ResolveBlocks() => Blocks;
    private BrainOperations ResolveBrain() => Brain;
    private WorkflowCalls ResolveCalls() => Calls;
    private DiscoveryCommands ResolveDiscovery() => Discovery;
    private EffortQueries ResolveEffort() => Effort;
    private LearningCommands ResolveLearning() => Learning;
    private MemoryQueries ResolveMemory() => Memory;
    private ExecutionQueries ResolveRecords() => Records;
    private RunCommands ResolveRuns() => Runs;
    private ToolCommands ResolveTools() => Tools;
    private RunServices ResolveServices() => services;
}
