using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class SessionsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton(sp => new LedgerSessions(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IContextStore>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<ActiveRunRegistry>(),
            sp.GetRequiredService<Func<LedgerBlockState>>(),
            sp.GetRequiredService<Func<BrainProfiles>>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<Func<LedgerRunLifecycle>>(),
            sp.GetRequiredService<Func<LedgerToolOperations>>(),
            sp.GetRequiredService<ISessionStateStore>()));
        services.AddSingleton(sp => new LedgerBlockState(
            sp.GetRequiredService<IExecutionChanges>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<Func<LedgerExecutionRecords>>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<LedgerToolOperations>(),
            sp.GetRequiredService<EvidencePolicy>()));
        services.AddSingleton(sp => new GrantAuthority(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IGrantStore>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<BrainPolicy>(),
            sp.GetRequiredService<Catalog>()));
    }
}
