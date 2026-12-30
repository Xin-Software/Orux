using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class ToolsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<AllowanceWait>();
        services.AddSingleton<CommandGrants>();
        services.AddSingleton<LocalCallAdmission>();
        services.AddSingleton<ResourceAccess>();
        services.AddSingleton<ResourceGrants>();
        services.AddSingleton<ShellRequests>();
        services.AddSingleton<ToolProposals>();
        services.AddSingleton(sp => new LedgerToolOperations(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IDispatchStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IBrainGuidance>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<ResourceAccess>(),
            sp.GetRequiredService<ShellRequests>(),
            sp.GetRequiredService<ResourceGrants>()));
    }
}
