using Microsoft.Extensions.DependencyInjection.Extensions;
using Orux.Hosting;
using Orux.Core.Messaging;

namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    private readonly bool captureEvidence;
    private readonly TimeProvider clock;

    private ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(this);
        services.AddOruxApplication();
        ServiceProvider provider = services.BuildServiceProvider();
        writer.Connect(provider);
        return provider;
    }

    internal static void AddLedger(IServiceCollection services)
    {
        AddDependencies(services);
    }

    private static void AddDependencies(IServiceCollection services)
    {
        services.AddSingleton<IUnitOfWork>(
            sp => sp.GetRequiredService<SqliteDatabase>().UnitOfWork);
        services.AddSingleton<Func<LedgerRunStore>>(
            sp => () => sp.GetRequiredService<SqliteDatabase>().RunStore);
        services.AddSingleton(
            sp => new EvidencePolicy(sp.GetRequiredService<SqliteDatabase>().captureEvidence));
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
        Add(services, db => db.writer.Checkpoint);
        Add(services, db => db.runtime.Brain.PromiseLedger);
        Add(services, db => db.runtime.Brain.Journal);
        Add(services, db => db.runtime.Brain.DelegatedTasks);
        Add(services, db => db.runtime.Discovery);
        Add(services, db => db.runtime.Brain.Disposition);
        Add(services, db => db.runtime.Documents);
        Add(services, db => db.writer.Document);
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
        Add(services, db => db.writer.Memory);
        Add(services, db => db.runtime.Learning.Personal);
        Add(services, db => db.runtime.Learning.Procedures);
        Add(services, db => db.runtime.Learning.ResearchQueries);
        Add(services, db => db.runtime.Brain.Resources);
        Add(services, db => db.runtime.Learning.Reviews);
        Add(services, db => db.runtime.Runs);
        Add(services, db => db.runtime.checkouts);
        Add(services, db => db.runtime.Sessions);
        Add(services, db => db.writer.Session);
        Add(services, db => db.runtime.Brain.Settlement);
        Add(services, db => db.runtime.Accounting);
        Add(services, db => db.runtime.Conversation);
        Add(services, db => (LedgerWorkflowDefinitions)db.runtime.Definitions);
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
        Add(services, db => db.clock);
        Add(services, db => db.runtime.Tools);
        Add(services, db => db.runtime.Calls);
        Add(services, db => db.runtime.Brain.DispatchQueue);
        Add(services, db => db.runtime.Learning.Publications);
    }

    private static void Add<T>(IServiceCollection services, Func<SqliteDatabase, T> resolve)
        where T : class =>
        services.TryAddSingleton(sp => resolve(sp.GetRequiredService<SqliteDatabase>()));
}
