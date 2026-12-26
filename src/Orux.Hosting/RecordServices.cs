using Orux.Application;
using Orux.Core;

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
    }

    internal static void AddEmbeddings(
        IServiceCollection services,
        Catalog catalog,
        IConfiguration config)
    {
        services.AddSingleton(
            sp =>
                new DocumentEmbeddings(
                    sp.GetRequiredService<ICommandBus>(),
                    sp.GetRequiredService<IQueryBus>(),
                    catalog,
                    config));
        services.AddHostedService(sp => sp.GetRequiredService<DocumentEmbeddings>());
    }
}
