using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal static class RecordServices
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<RecordOperations>();
        services.AddSingleton<LocalRecords>();
        services.AddSingleton<RecallRecords>();
        services.AddSingleton<LearningRecords>();
        services.AddSingleton<HistoryRecords>();
        services.AddSingleton<OrientationRecords>();
        services.AddSingleton<ExperienceRecords>();
        services.AddSingleton<AttentionRecords>();
        services.AddSingleton<CognitiveRecords>();
        services.AddSingleton<RecordTools>();
        services.AddSingleton<ResourceInspection>();
        services.AddSingleton<ProcedureChanges>();
    }

    internal static void RegisterPersistence(IServiceCollection services)
    {
        services.AddOruxApplication();
        Add(services, db => db.Access);
        Add(services, db => db.Attention);
        Add(services, db => db.Blocks);
        Add(services, db => db.Budget);
        Add(services, db => db.Calls);
        Add(services, db => db.Conversation);
        Add(services, db => db.Discovery);
        Add(services, db => db.Documents);
        Add(services, db => db.Effort);
        Add(services, db => db.Events);
        Add(services, db => db.Limits);
        Add(services, db => db.Memory);
        Add(services, db => db.Records);
        Add(services, db => db.Runs);
        Add(services, db => db.Sessions);
        Add(services, db => db.Tools);

        Add(services, db => db.Learning.Activation);
        Add(services, db => db.Learning.Beliefs);
        Add(services, db => db.Learning.Changes);
        Add(services, db => db.Learning.EvidenceQueries);
        Add(services, db => db.Learning.Experiments);
        Add(services, db => db.Learning.Personal);
        Add(services, db => db.Learning.Procedures);
        Add(services, db => db.Learning.Publications);
        Add(services, db => db.Learning.ResearchQueries);

        Add(services, db => db.Brain.Commitments);
        Add(services, db => db.Brain.Configuration);
        Add(services, db => db.Brain.DelegatedTasks);
        Add(services, db => db.Brain.DispatchQueue);
        Add(services, db => db.Brain.Inbox);
        Add(services, db => db.Brain.Journal);
        Add(services, db => db.Brain.Profiles);
        Add(services, db => db.Brain.Resources);
        Add(services, db => db.Brain.Stimuli);
    }

    private static void Add<T>(IServiceCollection services, Func<SqliteDatabase, T> select)
        where T : class =>
        services.AddSingleton(sp => select(sp.GetRequiredService<SqliteDatabase>()));
}
