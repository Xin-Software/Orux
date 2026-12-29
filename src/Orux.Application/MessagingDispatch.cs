using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application;

/// <summary>Connects synchronous ledger callers to the shared framework.</summary>
public static class LedgerRequests
{
    /// <summary>Executes one command and waits for commit.</summary>
    public static Result<T> Send<TCommand, T>(
        this ICommandBus bus, TCommand command, CancellationToken cancellation = default)
        where TCommand : ICommand<T> =>
        bus.SendAsync<TCommand, T>(command, cancellation).GetAwaiter().GetResult();

    /// <summary>Reads a projection without starting a write transaction.</summary>
    public static Result<T> Get<TQuery, T>(
        this IQueryBus bus, TQuery query, CancellationToken cancellation = default)
        where TQuery : IQuery<T> =>
        bus.GetAsync<TQuery, T>(query, cancellation).GetAwaiter().GetResult();

    /// <summary>Throws the API rejection at boundaries that require a value.</summary>
    public static T Require<T>(this Result<T> result) =>
        result.IsSuccess ? result.Value! : throw result.Error switch
        {
            RequestError error => new ApiError(error.Status, error.Code),
            _ => new ApiError(500, "internal_error"),
        };
}

internal sealed class ScopedCommandBus(IServiceScopeFactory scopes) : ICommandBus
{
    /// <inheritdoc />
    public async Task<Result<T>> SendAsync<TCommand, T>(
        TCommand command, CancellationToken cancellationToken = default)
        where TCommand : ICommand<T>
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IServiceScope scope = scopes.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        if (command is IRecoverableCommand)
            services.GetRequiredService<LedgerUnitOfWork>().Recoverable = true;
        CommandBus bus = services.GetRequiredService<CommandBus>();
        return await bus.SendAsync<TCommand, T>(command, cancellationToken).ConfigureAwait(false);
    }
}

// A paged projection releases the connection between bounded batches.
internal interface IPagedProjection;

internal sealed class ScopedQueryBus(IServiceScopeFactory scopes) : IQueryBus
{
    /// <inheritdoc />
    public async Task<Result<T>> GetAsync<TQuery, T>(
        TQuery query, CancellationToken cancellationToken = default)
        where TQuery : IQuery<T>
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IServiceScope scope = scopes.CreateScope();
        QueryBus bus = scope.ServiceProvider.GetRequiredService<QueryBus>();
        // Standalone and offline queries do not require a live ledger.
        IProjectionScope? reads = scope.ServiceProvider.GetService<IProjectionScope>();
        if (reads == null || query is IPagedProjection)
            return await bus.GetAsync<TQuery, T>(query, cancellationToken).ConfigureAwait(false);
        return reads.Read(() =>
            bus.GetAsync<TQuery, T>(query, cancellationToken).GetAwaiter().GetResult());
    }
}

internal sealed class LedgerUnitOfWork(
    ILedgerTransaction transaction, IUnitOfWorkExecutionContext context) : IUnitOfWork
{
    internal bool Recoverable { get; set; }

    /// <inheritdoc />
    public Task<Result<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        using IDisposable depth = context.Enter();
        try
        {
            return Task.FromResult(transaction.Execute(
                () => operation(cancellationToken).GetAwaiter().GetResult(),
                cancellationToken,
                Recoverable));
        }
        catch (InvalidOperationException error) when (error.Message ==
            "Max dispatch iterations reached. Possible infinite loop in event handling.")
        {
            return Task.FromResult(Result<T>.Failure(new RequestError(500, "domain_event_cycle")));
        }
    }
}
