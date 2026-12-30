using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application.Ledger;

internal static class SessionsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<EnvironmentSelection>();
        services.AddSingleton<SessionCheckouts>();
        services.AddSingleton<SessionDelegation>();
        services.AddSingleton<SessionRelease>();
        services.AddSingleton(sp => new LedgerSessions(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IContextStore>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ISessionStateStore>()));
        services.AddSingleton(sp => new LedgerBlockState(
            sp.GetRequiredService<IExecutionChanges>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<LedgerExecutionRecords>(),
            sp.GetRequiredService<LedgerSessions>(),
            sp.GetRequiredService<LedgerToolOperations>(),
            sp.GetRequiredService<EvidencePolicy>(),
            sp.GetRequiredService<ExecutionEvidence>()));
        services.AddSingleton(sp => new GrantAuthority(
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IExecutionStore>(),
            sp.GetRequiredService<IGrantStore>(),
            sp.GetRequiredService<ILedgerSynchronization>(),
            sp.GetRequiredService<BrainPolicy>(),
            sp.GetRequiredService<Catalog>()));
    }
}
