using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

/// <summary>Owns the application runtime and its ledger lifetime.</summary>
public sealed partial class ApplicationRuntime : IDisposable
{
    private readonly RunSignals signals;
    internal IServiceProvider Services => messages;
    private readonly ServiceProvider messages;

    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => Resolve<ResourceAccounting>();
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions => Resolve<WorkflowDefinitions>();
    /// <summary>Gets the checkpoint contract for workflow extensions.</summary>
    public ICheckpoints Checkpoints => Blocks;

    /// <summary>Gets the catalog of workflow resources.</summary>
    public Catalog Catalog { get; }
    private ActiveRunRegistry Active { get; }
    /// <summary>Gets the limits used to govern runs.</summary>
    public ExecutionLimits Limits { get; }

    /// <summary>Connects runtime services to one ledger.</summary>
    public ApplicationRuntime(
        IServiceCollection services,
        ExecutionLimits? limits,
        Catalog? catalog,
        ActiveRunRegistry active,
        bool captureEvidence,
        TimeProvider? clock,
        Action<IServiceCollection>? configure = null)
    {
        Active = active;
        try
        {
            Catalog = catalog ?? new();
            Limits = limits ?? new ExecutionLimits();
            Limits.Weekly?.Validate();
            services.AddSingleton(Active);
            services.AddSingleton(Catalog);
            services.AddSingleton(Limits);
            services.AddSingleton(clock ?? TimeProvider.System);
            services.AddSingleton(new EvidencePolicy(captureEvidence));
            services.AddApplication();
            foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
                services.Add(descriptor);
            foreach (ServiceDescriptor descriptor in Capabilities)
                services.Add(descriptor);
            services.AddSingleton<RuntimeRecovery>();
            configure?.Invoke(services);
            messages = services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateScopes = true });
            signals = Resolve<RunSignals>();
            Resolve<RuntimeRecovery>().Run();
            Active.CancellationSettled += signals.Wake;
        }
        catch
        {
            messages?.Dispose();
            throw;
        }
    }

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        Active.CancellationSettled -= signals.Wake;
        signals.Stop();
        messages.Dispose();
    }
}
