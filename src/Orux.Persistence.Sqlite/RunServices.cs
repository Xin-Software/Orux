namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Only the composition code sees the coordinator. Each service receives its specific hooks.
    private sealed class RunServices
    {
        internal Commitments Commitments { get; }
        internal DelegatedTasks DelegatedTasks { get; }
        internal BrainCycle BrainCycle { get; }
        internal Settlement Settlement { get; }
        internal ExecutionLifecycle ExecutionLifecycle { get; }
        internal ExecutionRecovery ExecutionRecovery { get; }

        internal RunServices(RunStore store)
        {
            ExecutionRecovery = new(
                store.writer,
                store.Limits,
                store.HasOpenAttempt);
            ExecutionLifecycle = new(
                store.writer,
                ExecutionRecovery,
                store.Catalog,
                store.Active,
                store.Wake,
                run => store.ReleaseIfIdle(store.TraceParent(run).Root),
                store.NotifySubscribers,
                store.ValidOutput,
                store.PublishContext);
            Settlement = new(
                store.writer,
                run => store.Get("local", run),
                store.PublishingProcedure,
                store.GrantCurrent,
                store.RecoverDecision,
                store.AwaitAllowance,
                store.SaveCandidate,
                store.CommitDisposition,
                store.Limits);
            BrainCycle = new(
                store.writer,
                Settlement,
                store.RefreshBrainQueue,
                store.PinFocus,
                store.PrepareActivation);
            DelegatedTasks = new(
                store.writer,
                store.Catalog,
                () => store.RequireBrain().Active,
                store.CurrentProfile,
                store.RequireProfile,
                store.ProtectedWorkflow,
                version => store.Audit(null, "brain/permit", version),
                store.AdmitTask);
            Commitments = new(
                store.writer,
                store.Catalog,
                run => store.Activation(run).Item,
                store.CommandProfile,
                store.CaptureSubject,
                store.FinishManualExperiment,
                store.Wake);
        }
    }
}
