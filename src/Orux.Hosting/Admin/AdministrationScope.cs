using Orux.Application.Administration;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal static class AdministrationScope
{
    // Administrative tools must work without starting workers or creating a ledger.
    internal static ServiceProvider Open(string? file, Action? save = null)
    {
        var services = new ServiceCollection();
        services.AddAdministration();
        services.AddSqliteAdministration(file, save == null ? null : Protocol.Owner);
        if (save != null)
            services.AddSingleton<SaveProviderRemoval>(save.Invoke);
        return services.BuildServiceProvider();
    }
}
