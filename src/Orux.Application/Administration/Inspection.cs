using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Administration;

/// <summary>Registers only the handlers that can run outside the service.</summary>
public static class AdministrationServices
{
    /// <summary>Uses the same buses and transaction middleware as the runtime.</summary>
    public static void AddAdministration(this IServiceCollection services)
    {
        services.AddScoped<ProviderRemovalEdit>();
        services.AddMessaging(typeof(AdministrationServices).Assembly, administration: true);
    }
}

/// <summary>Reads the offline service counters.</summary>
public sealed record ReadLedgerStatus : IQuery<LedgerStatus>;

internal sealed class ReadLedgerStatusHandler(IAdministrationReader store)
    : ISyncQueryHandler<ReadLedgerStatus, LedgerStatus>
{
    /// <inheritdoc />
    public Result<LedgerStatus> Handle(ReadLedgerStatus query, CancellationToken cancellation) =>
        Result<LedgerStatus>.Success(store.Status());
}

/// <summary>Checks whether native execution checkpoints are available.</summary>
public sealed record CheckNativeState : IQuery<bool>;

internal sealed class CheckNativeStateHandler(IAdministrationReader store)
    : ISyncQueryHandler<CheckNativeState, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(CheckNativeState query, CancellationToken cancellation) =>
        Result<bool>.Success(store.HasCheckpoints());
}

/// <summary>Checks a backup or the active ledger for the supplied owner.</summary>
public sealed record VerifyDatabase(string? Owner) : IQuery<bool>;

internal sealed class VerifyDatabaseHandler(IAdministrationReader store)
    : ISyncQueryHandler<VerifyDatabase, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(VerifyDatabase query, CancellationToken cancellation)
    {
        store.Verify(query.Owner);
        return Result<bool>.Success(true);
    }
}

/// <summary>Checks whether resource policy can be changed safely.</summary>
public sealed record RequireIdleLedger : IQuery<bool>;

internal sealed class RequireIdleLedgerHandler(IAdministrationReader store)
    : ISyncQueryHandler<RequireIdleLedger, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RequireIdleLedger query, CancellationToken cancellation)
    {
        if (store.HasCheckout())
            throw new InvalidDataException("An execution still owns checkout.");
        if (store.RequiresDrain())
            throw new InvalidDataException(
                "Drain active and resolve uncertain runs before changing resource policy.");
        return Result<bool>.Success(true);
    }
}

/// <summary>Finds persisted workflows that depend on a global type.</summary>
public sealed record FindTypeConsumers(string Id) : IQuery<List<string>>;

internal sealed class FindTypeConsumersHandler(IAdministrationReader store)
    : ISyncQueryHandler<FindTypeConsumers, List<string>>
{
    /// <inheritdoc />
    public Result<List<string>> Handle(FindTypeConsumers query, CancellationToken cancellation) =>
        Result<List<string>>.Success(store.TypeConsumers(query.Id));
}
