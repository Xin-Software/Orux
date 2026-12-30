using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    private readonly bool captureEvidence;
    private readonly TimeProvider clock;

    private ServiceProvider CreateServices()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(this);
        Services<ApplicationLedger>.Register(services);
        foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
            services.Add(descriptor);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private T Resolve<T>() where T : class => messages.GetRequiredService<T>();

    /// <summary>Shares the database runtime with the host's own message pipeline.</summary>
    public static void RegisterServices<TLedger>(IServiceCollection services)
        where TLedger : ApplicationLedger
    {
        Services<TLedger>.Register(services);
        foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
        {
            Type type = descriptor.ServiceType;
            services.TryAddSingleton(type, sp =>
                sp.GetRequiredService<TLedger>().messages.GetRequiredService(type));
        }
    }

    private static class Services<TLedger> where TLedger : ApplicationLedger
    {
        internal static void Register(IServiceCollection services)
        {
            services.AddApplication();
            Add(services, db => db.storage.RunStore);
            Add(services, db => db.storage.RunReader);
            Add(services, db => db.storage.DispatchReader);
            Add<IRunSetup>(services, db => db.Resolve<RunSetup>());
            services.TryAddSingleton<IRunSessionPolicy, RunSessionPolicy>();
            services.AddSingleton<IObjectiveQueue>(
                sp => sp.GetRequiredService<TLedger>().Budget);
            services.AddSingleton<ILedgerTransaction>(
                sp => sp.GetRequiredService<TLedger>().UnitOfWork);
            services.TryAddSingleton<IWorkflowInvocations>(
                sp => sp.GetRequiredService<TLedger>().Invocations);
            AddRuntime(services);
            AddDependencies(services);
            AddStorage(services);
            ReaderRegistration<TLedger>.Register(services);
            RegisterCapabilities(services);
        }

        private static void AddRuntime(IServiceCollection services)
        {
            services.AddSingleton<IRunAdmission>(
                sp => sp.GetRequiredService<TLedger>().Admission);
            services.AddSingleton<ISessionQueries>(
                sp => sp.GetRequiredService<TLedger>().SessionStore);
            services.AddSingleton<ISessionStore>(
                sp => sp.GetRequiredService<TLedger>().SessionStore);
            services.AddSingleton<IResourceAccounting>(
                sp =>
                    sp.GetRequiredService<TLedger>().Accounting);
            services.AddSingleton<IExecutionRecords>(
                sp => sp.GetRequiredService<TLedger>().ExecutionRecords);
            services.AddSingleton<IManagedPublications>(
                sp => sp.GetRequiredService<ManagedPublications>());
            services.AddSingleton<IWorkflowDefinitions>(
                sp =>
                    sp.GetRequiredService<TLedger>().Definitions);
            services.AddSingleton<IRunDispatch>(
                sp => sp.GetRequiredService<TLedger>().Dispatch);
            services.AddSingleton<IBlockState>(
                sp => sp.GetRequiredService<TLedger>().BlockState);
            services.AddSingleton<IResourceUse>(
                sp => sp.GetRequiredService<TLedger>().ToolOperations);
            services.AddSingleton<IToolOperations>(
                sp => sp.GetRequiredService<TLedger>().ToolOperations);
            services.TryAddSingleton<ICheckpoints>(
                sp => sp.GetRequiredService<TLedger>().Checkpoints);
        }

        private static void AddDependencies(IServiceCollection services)
        {
            services.AddSingleton(
                sp => new EvidencePolicy(sp.GetRequiredService<TLedger>().captureEvidence));
            Add(services, db => db.Active);
            Add(services, db => db.Catalog);
            Add(services, db => db.Limits);
            Add(services, db => db.clock);
        }

        private static void AddStorage(IServiceCollection services)
        {
            Add(services, db => db.storage.Writer.Brain);
            Add(services, db => db.storage.Writer.Checkpoint);
            Add(services, db => db.storage.Writer.Context);
            Add(services, db => db.storage.Writer.Conversation);
            Add(services, db => db.storage.Writer.Discovery);
            Add(services, db => db.storage.Writer.Dispatch);
            Add(services, db => db.storage.Writer.Document);
            Add(services, db => db.storage.Writer.Execution);
            Add(services, db => db.storage.Writer.Grant);
            Add(services, db => db.storage.Writer.Memory);
            Add(services, db => db.storage.Writer.Promise);
            Add(services, db => db.storage.Writer.Relationship);
            Add(services, db => db.storage.Writer.Session);
            Add(services, db => db.storage.Writer.Task);
            Add(services, db => db.storage.Writer.Usage);
            Add(services, db => db.storage.Writer.Workflow);
        }

        private static void Add<T>(IServiceCollection services, Func<ApplicationLedger, T> resolve)
            where T : class =>
            services.TryAddSingleton(sp => resolve(sp.GetRequiredService<TLedger>()));
    }

    private static void RegisterCapabilities(IServiceCollection services)
    {
        services.TryAddSingleton<IBrainGuidance>(sp => sp.GetRequiredService<BrainGuidance>());
        services.TryAddSingleton<ICommandCredentials>(
            sp => sp.GetRequiredService<CommandCredentials>());
        services.TryAddSingleton<ICommandRequests>(sp => sp.GetRequiredService<ShellRequests>());
        services.TryAddSingleton<IDiscoveryDispatch>(
            sp => sp.GetRequiredService<DiscoveryDispatch>());
    }
}
