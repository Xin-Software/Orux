using Orux.Application;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

/// <summary>Connects application handlers to one registered SQLite database.</summary>
public static class ApplicationServices
{
    /// <summary>Registers the command and query buses for hosted or embedded use.</summary>
    public static IServiceCollection AddOruxApplication(this IServiceCollection services)
    {
        ApplicationLedger.RegisterServices<SqliteDatabase>(services);
        return services;
    }
}
