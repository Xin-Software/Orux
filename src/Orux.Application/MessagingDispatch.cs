using Orux.Domain;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;

namespace Orux.Application;

internal sealed class CommandBus(IServiceScopeFactory scopes) : ICommandBus
{
    /// <inheritdoc />
    public Result<T> Send<TCommand, T>(TCommand command, CancellationToken cancellation = default)
        where TCommand : ICommand<T>
    {
        cancellation.ThrowIfCancellationRequested();
        using IServiceScope scope = scopes.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        ICommandHandler<TCommand, T> handler =
            services.GetServices<ICommandHandler<TCommand, T>>().Single();
        Func<Result<T>> pipeline = () => HandlerResult.Invoke(
            () => handler.Handle(command, cancellation));
        IEnumerable<ICommandMiddleware<TCommand, T>> steps =
            services.GetServices<ICommandMiddleware<TCommand, T>>();
        foreach (ICommandMiddleware<TCommand, T> step in steps.Reverse())
        {
            Func<Result<T>> next = pipeline;
            pipeline = () => step.Handle(command, next, cancellation);
        }
        return pipeline();
    }
}

internal sealed class QueryBus(IServiceScopeFactory scopes) : IQueryBus
{
    /// <inheritdoc />
    public Result<T> Get<TQuery, T>(TQuery query, CancellationToken cancellation = default)
        where TQuery : IQuery<T>
    {
        cancellation.ThrowIfCancellationRequested();
        using IServiceScope scope = scopes.CreateScope();
        IQueryHandler<TQuery, T> handler =
            scope.ServiceProvider.GetServices<IQueryHandler<TQuery, T>>().Single();
        return HandlerResult.Invoke(() => handler.Handle(query, cancellation));
    }
}

internal sealed class UnitOfWorkMiddleware<TCommand, T>(IUnitOfWork transaction)
    : ICommandMiddleware<TCommand, T>
    where TCommand : ICommand<T>
{
    /// <inheritdoc />
    public Result<T> Handle(TCommand command, Func<Result<T>> next, CancellationToken cancellation)
        => transaction.Execute(next, cancellation, command is IRecoverableCommand);
}

internal sealed class EventSink : IEventSink
{
    private readonly Queue<DomainEvent> pending = new();

    /// <inheritdoc />
    public void Add(DomainEvent item) => pending.Enqueue(item);

    internal int Count => pending.Count;
    internal DomainEvent Take() => pending.Dequeue();
}

internal sealed class DispatchEventsMiddleware<TCommand, T>(
    EventSink events,
    IServiceProvider services) : ICommandMiddleware<TCommand, T>
    where TCommand : ICommand<T>
{
    private const int MaximumRounds = 25;

    /// <inheritdoc />
    public Result<T> Handle(TCommand command, Func<Result<T>> next, CancellationToken cancellation)
    {
        Result<T> result = next();
        if (result.Error != null)
            return result;
        for (int round = 0; events.Count > 0; round++)
        {
            if (round == MaximumRounds)
                return Result<T>.Failure(new(500, "domain_event_cycle"));
            // Events raised by this batch belong to the next round.
            for (int remaining = events.Count; remaining > 0; remaining--)
            {
                if (Dispatch(events.Take(), cancellation) is { } error)
                    return Result<T>.Failure(error);
            }
        }
        return result;
    }

    private Error? Dispatch(DomainEvent item, CancellationToken cancellation)
    {
        foreach (IEventHandler handler in services.GetKeyedServices<IEventHandler>(item.GetType()))
        {
            cancellation.ThrowIfCancellationRequested();
            if (handler.Handle(item, cancellation).Error is { } error)
                return error;
        }
        return null;
    }
}

internal static class HandlerResult
{
    internal static Result<T> Invoke<T>(Func<Result<T>> handle)
    {
        try
        {
            return handle();
        }
        catch (ApiError error) when (error.GetType() == typeof(ApiError))
        {
            return Result<T>.Failure(new(error.Status, error.Message));
        }
    }
}
