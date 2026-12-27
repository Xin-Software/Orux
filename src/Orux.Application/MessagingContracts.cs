using Orux.Core;

namespace Orux.Application;

/// <summary>Preserves the HTTP status and public error code of a rejected request.</summary>
public sealed record RequestError(int Status, string Code) : Error(Code);

/// <summary>Commits accepted results and rolls back failures and exceptions.</summary>
public interface ILedgerTransaction
{
    /// <summary>Runs a synchronous operation under the ledger writer lock.</summary>
    Result<T> Execute<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable);
}

// Ledger handlers must finish on the thread that owns the SQLite writer lock.
internal interface ISyncCommandHandler<TCommand, T> : ICommandHandler<TCommand, T>
    where TCommand : ICommand<T>
{
    Result<T> Handle(TCommand command, CancellationToken cancellation);

    Task<Result<T>> ICommandHandler<TCommand, T>.HandleAsync(
        TCommand command, CancellationToken cancellationToken) =>
        HandlerResult.Invoke(() => Handle(command, cancellationToken), cancellationToken);
}

internal interface ISyncQueryHandler<TQuery, T> : IQueryHandler<TQuery, T>
    where TQuery : IQuery<T>
{
    Result<T> Handle(TQuery query, CancellationToken cancellation);

    Task<Result<T>> IQueryHandler<TQuery, T>.HandleAsync(
        TQuery query, CancellationToken cancellationToken) =>
        HandlerResult.Invoke(() => Handle(query, cancellationToken), cancellationToken);
}

internal sealed record Notification<T>(T Payload) : Event where T : DomainEvent;

internal interface ISyncEventHandler<T> : IEventHandler<Notification<T>> where T : DomainEvent
{
    Result<Unit> Handle(T item, CancellationToken cancellation);

    Task<Result<Unit>> IEventHandler<Notification<T>>.HandleAsync(
        Notification<T> item, CancellationToken cancellationToken) =>
        HandlerResult.Invoke(() => Handle(item.Payload, cancellationToken), cancellationToken);
}

internal static class HandlerResult
{
    internal static void Raise<T>(this IEventSink sink, T item) where T : DomainEvent =>
        sink.Add(new Notification<T>(item));

    internal static Task<Result<T>> Invoke<T>(Func<Result<T>> handle, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return Task.FromResult(handle());
        }
        catch (ApiError error) when (error.GetType() == typeof(ApiError))
        {
            return Task.FromResult(
                Result<T>.Failure(new RequestError(error.Status, error.Message)));
        }
    }
}

internal interface IRecoverableCommand;

/// <summary>Records objectives for newly admitted root runs.</summary>
internal interface IObjectiveQueue
{
    /// <summary>Queues the objective for an admitted run.</summary>
    void QueueObjective(string id, string version);
}
