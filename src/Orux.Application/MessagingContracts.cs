using Orux.Core;

namespace Orux.Application;

/// <summary>Identifies a state transition and its result type.</summary>
public interface ICommand<T>;

/// <summary>Identifies a read operation and its result type.</summary>
public interface IQuery<T>;

/// <summary>Executes each command in an independent scope.</summary>
public interface ICommandBus
{
    /// <summary>Returns after all transactional handlers finish.</summary>
    Result<T> Send<TCommand, T>(TCommand command, CancellationToken cancellation = default)
        where TCommand : ICommand<T>;
}

/// <summary>Dispatches reads without starting a write transaction.</summary>
public interface IQueryBus
{
    /// <summary>Executes one query.</summary>
    Result<T> Get<TQuery, T>(TQuery query, CancellationToken cancellation = default)
        where TQuery : IQuery<T>;
}

internal interface ICommandHandler<TCommand, T>
    where TCommand : ICommand<T>
{
    Result<T> Handle(TCommand command, CancellationToken cancellation);
}

internal interface IQueryHandler<TQuery, T>
    where TQuery : IQuery<T>
{
    Result<T> Handle(TQuery query, CancellationToken cancellation);
}

internal interface ICommandMiddleware<TCommand, T>
    where TCommand : ICommand<T>
{
    Result<T> Handle(TCommand command, Func<Result<T>> next, CancellationToken cancellation);
}

/// <summary>Represents a successful operation with no return payload.</summary>
public readonly record struct Unit;

internal abstract record DomainEvent;

internal interface IEventHandler
{
    Result<Unit> Handle(DomainEvent item, CancellationToken cancellation);
}

internal interface IEventHandler<T> : IEventHandler
    where T : DomainEvent
{
    Result<Unit> Handle(T item, CancellationToken cancellation);

    Result<Unit> IEventHandler.Handle(DomainEvent item, CancellationToken cancellation) =>
        Handle((T)item, cancellation);
}

internal interface IEventSink
{
    void Add(DomainEvent item);
}

internal interface IRecoverableCommand;

/// <summary>Validates and inserts idempotent root submissions.</summary>
internal interface IRunStore
{
    /// <summary>Returns an earlier submission for the same idempotency key.</summary>
    Run? Prior(string owner, string key, string fingerprint);
    /// <summary>Checks admission.</summary>
    void CheckAdmission(string owner, Submission input);
    /// <summary>Inserts run.</summary>
    Run InsertRun(string owner, Submission input);
}

/// <summary>Records objectives for newly admitted root runs.</summary>
internal interface IObjectiveQueue
{
    /// <summary>Queues the objective for an admitted run.</summary>
    void QueueObjective(Run run);
}
