using Orux.Core;

namespace Orux.Application;

/// <summary>Owns the application runtime and its ledger lifetime.</summary>
public abstract partial class ApplicationLedger : IDisposable
{
    private readonly RunSignals signals;
    private readonly ILedgerConnection storage;
    private readonly Microsoft.Extensions.DependencyInjection.ServiceProvider messages;

    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => Resolve<ResourceAccounting>();
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions => Resolve<LedgerWorkflowDefinitions>();
    /// <summary>Gets the checkpoint contract for workflow extensions.</summary>
    public ICheckpoints Checkpoints => Blocks;

    /// <summary>Gets the catalog of workflow resources.</summary>
    public Catalog Catalog { get; }
    private ActiveRunRegistry Active { get; }
    /// <summary>Gets the limits used to govern runs.</summary>
    public ExecutionLimits Limits { get; }

    /// <summary>Connects runtime services to one ledger.</summary>
    protected ApplicationLedger(
        ILedgerConnection connection,
        ExecutionLimits? limits,
        Catalog? catalog,
        ActiveRunRegistry active,
        bool captureEvidence,
        TimeProvider? clock)
    {
        storage = connection;
        Active = active;
        try
        {
            Catalog = catalog ?? new();
            Limits = limits ?? new ExecutionLimits();
            Limits.Weekly?.Validate();
            this.captureEvidence = captureEvidence;
            this.clock = clock ?? TimeProvider.System;
            messages = CreateServices();
            signals = Resolve<RunSignals>();
            Runs = Resolve<LedgerRunLifecycle>();
            storage.Initialize(
                Catalog.Access.Owner,
                Memory.IndexDialogueLinks,
                Resolve<SessionCheckouts>().ReleaseIfIdle,
                Catalog.Access.RefreshEnvironments == null ? null : Access.RecoverEnvironments);
            Active.CancellationSettled += signals.Wake;
        }
        catch
        {
            messages?.Dispose();
            storage.Dispose();
            throw;
        }
    }

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        messages.Dispose();
        Active.CancellationSettled -= signals.Wake;
        storage.Dispose();
        signals.Stop();
    }
}
