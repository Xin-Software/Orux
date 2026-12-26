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
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Access);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Activation);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Attention);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Beliefs);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Blocks);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Budget);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Calls);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Changes);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Commitments);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Configuration);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Conversation);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().DelegatedTasks);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Discovery);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().DispatchQueue);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Documents);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Effort);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Events);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().EvidenceQueries);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Experiments);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Inbox);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Journal);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Limits);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Memory);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Personal);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Procedures);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Profiles);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Publications);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Records);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().ResearchQueries);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Resources);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Runs);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Sessions);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Stimuli);
        services.AddSingleton(sp => sp.GetRequiredService<SqliteDatabase>().Tools);
    }
}
