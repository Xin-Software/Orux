using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

public sealed partial class ApplicationRuntime
{
    private readonly bool captureEvidence;
    private readonly TimeProvider clock;

    private ServiceProvider CreateServices()
    {
        IServiceCollection services = new ServiceCollection();
        services.AddSingleton(this);
        Services.Register(services);
        foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
            services.Add(descriptor);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private T Resolve<T>() where T : class => messages.GetRequiredService<T>();

    /// <summary>Shares the database runtime with the host's own message pipeline.</summary>
    internal static void RegisterServices(IServiceCollection services)
    {
        Services.Register(services);
        foreach (ServiceDescriptor descriptor in RuntimeRegistration.Shared)
        {
            Type type = descriptor.ServiceType;
            services.TryAddSingleton(type, sp =>
                sp.GetRequiredService<ApplicationRuntime>().messages.GetRequiredService(type));
        }
    }

    private static class Services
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
                sp => sp.GetRequiredService<ApplicationRuntime>().Budget);
            services.AddSingleton<ICommandTransaction>(
                sp => sp.GetRequiredService<ApplicationRuntime>().storage.Writer);
            services.TryAddSingleton<IWorkflowInvocations>(
                sp => sp.GetRequiredService<ApplicationRuntime>().Invocations);
            AddRuntime(services);
            AddDependencies(services);
            AddStorage(services);
            ReaderRegistration.Register(services);
            RegisterCapabilities(services);
        }

        private static void AddRuntime(IServiceCollection services)
        {
            services.AddSingleton<IRunAdmission>(
                sp => sp.GetRequiredService<ApplicationRuntime>().Admission);
            services.AddSingleton<ISessionQueries>(
                sp => sp.GetRequiredService<ApplicationRuntime>().SessionStore);
            services.AddSingleton<ISessionStore>(
                sp => sp.GetRequiredService<ApplicationRuntime>().SessionStore);
            services.AddSingleton<IResourceAccounting>(
                sp =>
                    sp.GetRequiredService<ApplicationRuntime>().Accounting);
            services.AddSingleton<IExecutionRecords>(
                sp => sp.GetRequiredService<ApplicationRuntime>().ExecutionRecords);
            services.AddSingleton<IManagedPublications>(
                sp => sp.GetRequiredService<ManagedPublications>());
            services.AddSingleton<IWorkflowDefinitions>(
                sp =>
                    sp.GetRequiredService<ApplicationRuntime>().Definitions);
            services.AddSingleton<IRunDispatch>(
                sp => sp.GetRequiredService<ApplicationRuntime>().Dispatch);
            services.AddSingleton<IBlockState>(
                sp => sp.GetRequiredService<ApplicationRuntime>().BlockState);
            services.AddSingleton<IResourceUse>(
                sp => sp.GetRequiredService<ApplicationRuntime>().ToolOperations);
            services.AddSingleton<IToolOperations>(
                sp => sp.GetRequiredService<ApplicationRuntime>().ToolOperations);
            services.TryAddSingleton<ICheckpoints>(
                sp => sp.GetRequiredService<ApplicationRuntime>().Checkpoints);
        }

        private static void AddDependencies(IServiceCollection services)
        {
            services.AddSingleton(
                sp => new EvidencePolicy(
                    sp.GetRequiredService<ApplicationRuntime>().captureEvidence));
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
    }

    private static void Add<T>(IServiceCollection services, Func<ApplicationRuntime, T> resolve)
        where T : class =>
        services.TryAddSingleton(sp => resolve(sp.GetRequiredService<ApplicationRuntime>()));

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
