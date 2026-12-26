using Orux.Application;
using Orux.Core.Messaging;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

/// <summary>Connects application handlers to one registered SQLite database.</summary>
public static class ApplicationServices
{
    /// <summary>Registers the command and query buses for hosted or embedded use.</summary>
    public static IServiceCollection AddOruxApplication(this IServiceCollection services)
    {
        services.AddSingleton<IUnitOfWork>(
            sp => sp.GetRequiredService<SqliteDatabase>().UnitOfWork);
        services.AddSingleton<IRunStore>(
            sp => sp.GetRequiredService<SqliteDatabase>().RunStore);
        services.AddSingleton<IObjectiveQueue>(
            sp => sp.GetRequiredService<SqliteDatabase>().Budget);
        services.AddApplication();
        return services;
    }
}
