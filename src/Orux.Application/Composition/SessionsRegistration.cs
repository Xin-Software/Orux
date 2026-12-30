using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Composition;

internal static class SessionsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<SessionContexts>();
        services.AddSingleton<SessionManagement>();
        services.AddSingleton<EnvironmentSelection>();
        services.AddSingleton<SessionCheckouts>();
        services.AddSingleton<SessionDelegation>();
        services.AddSingleton<SessionRelease>();
        services.AddSingleton<SessionOperations>();
        services.AddSingleton<BlockState>();
        services.AddSingleton(sp => new GrantAuthority(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IGrantStore>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<BrainPolicy>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<GrantAccessReader>()));
    }
}
