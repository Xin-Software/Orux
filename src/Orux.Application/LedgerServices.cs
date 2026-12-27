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
        var services = new ServiceCollection();
        services.AddSingleton(this);
        RegisterServices<ApplicationLedger>(services);
        ServiceProvider provider = services.BuildServiceProvider();
        writer.Connect(provider);
        return provider;
    }

    /// <summary>Registers application contracts against a single shared runtime.</summary>
    public static void RegisterServices<TLedger>(IServiceCollection services)
        where TLedger : ApplicationLedger =>
        Services<TLedger>.Register(services);

    private static class Services<TLedger> where TLedger : ApplicationLedger
    {
        internal static void Register(IServiceCollection services)
        {
            services.AddApplication();
            Add(services, db => db.storage.RunStore);
            Add(services, db => db.storage.RunReader);
            Add(services, db => db.storage.DispatchReader);
            Add(services, db => db.runtime.RunSetup);
            services.TryAddSingleton<IRunSessionPolicy, RunSessionPolicy>();
            services.AddSingleton<IObjectiveQueue>(
                sp => sp.GetRequiredService<TLedger>().Budget);
            services.AddSingleton<IUnitOfWork>(
                sp => sp.GetRequiredService<TLedger>().UnitOfWork);
            services.TryAddSingleton<IWorkflowInvocations>(
                sp => sp.GetRequiredService<TLedger>().Invocations);
            AddRuntime(services);
            AddDependencies(services);
            AddStorage(services);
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
            services.AddSingleton<IWorkflowDefinitions>(
                sp =>
                    sp.GetRequiredService<TLedger>().Definitions);
            services.AddSingleton<IHumanInteractions>(
                sp => sp.GetRequiredService<TLedger>().Interactions);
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
            Add(services, db => db.runtime.Learning.Activation);
            Add(services, db => db.Active);
            Add(services, db => db.runtime.Attention);
            Add(services, db => db.runtime.Learning.Beliefs);
            Add(services, db => db.runtime.Blocks);
            Add(services, db => db.runtime.Brain.Configuration);
            Add(services, db => db.runtime.Brain.Inbox);
            Add(services, db => db.runtime.Brain.Profiles);
            Add(services, db => db.runtime.Brain.Stimuli);
            Add(services, db => db.runtime.Budget);
            Add(services, db => db.runtime.Catalog);
            Add(services, db => db.runtime.Brain.PromiseLedger);
            Add(services, db => db.runtime.Brain.Journal);
            Add(services, db => db.runtime.Brain.DelegatedTasks);
            Add(services, db => db.runtime.Discovery);
            Add(services, db => db.runtime.Brain.Disposition);
            Add(services, db => db.runtime.Documents);
            Add(services, db => db.runtime.Effort);
            Add(services, db => db.runtime.Events);
            Add(services, db => db.runtime.Learning.ReflectionEvidence);
            Add(services, db => db.runtime.ExecutionLifecycle);
            Add(services, db => db.runtime.Limits);
            Add(services, db => db.runtime.Records);
            Add(services, db => db.runtime.ExecutionRecovery);
            Add(services, db => db.runtime.Learning.Experiments);
            Add(services, db => db.runtime.Access);
            Add(services, db => db.runtime.Definitions);
            Add(services, db => db.runtime.Learning.Changes);
            Add(services, db => db.runtime.Memory);
            Add(services, db => db.runtime.Learning.Personal);
            Add(services, db => db.runtime.Learning.Procedures);
            Add(services, db => db.runtime.Learning.ResearchQueries);
            Add(services, db => db.runtime.Brain.Resources);
            Add(services, db => db.runtime.Learning.Reviews);
            Add(services, db => db.runtime.Runs);
            Add(services, db => db.runtime.checkouts);
            Add(services, db => db.runtime.Sessions);
            Add(services, db => db.runtime.Brain.Settlement);
            Add(services, db => db.runtime.Accounting);
            Add(services, db => db.runtime.Conversation);
            Add(services, db => (LedgerWorkflowDefinitions)db.runtime.Definitions);
            Add(services, db => db.clock);
            Add(services, db => db.runtime.Tools);
            Add(services, db => db.runtime.Calls);
            Add(services, db => db.runtime.Brain.DispatchQueue);
            Add(services, db => db.runtime.Learning.Publications);
        }

        private static void AddStorage(IServiceCollection services)
        {
            Add(services, db => db.writer.Checkpoint);
            Add(services, db => db.writer.Document);
            Add(services, db => db.writer.Memory);
            Add(services, db => db.writer.Session);
            Add(services, db => db.writer.Storage);
            Add(services, db => db.writer.Brain);
            Add(services, db => db.writer.Storage.Brain);
            Add(services, db => db.writer.Storage.Context);
            Add(services, db => db.writer.Storage.Conversation);
            Add(services, db => db.writer.Storage.Discovery);
            Add(services, db => db.writer.Storage.Dispatch);
            Add(services, db => db.writer.Storage.Document);
            Add(services, db => db.writer.Storage.Execution);
            Add(services, db => db.writer.Storage.Grant);
            Add(services, db => db.writer.Promise);
            Add(services, db => db.writer.Storage.Promise);
            Add(services, db => db.writer.Storage.Relationship);
            Add(services, db => db.writer.Storage.Session);
            Add(services, db => db.writer.Usage);
            Add(services, db => db.writer.Storage.Usage);
            Add(services, db => db.writer.Workflow);
            Add(services, db => db.writer.Storage.Workflow);
        }

        private static void Add<T>(IServiceCollection services, Func<ApplicationLedger, T> resolve)
            where T : class =>
            services.TryAddSingleton(sp => resolve(sp.GetRequiredService<TLedger>()));
    }
}
