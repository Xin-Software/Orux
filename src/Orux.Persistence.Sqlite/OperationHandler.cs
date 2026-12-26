using Orux.Application;
using Orux.Core;
using Orux.Core.Messaging;

namespace Orux.Persistence.Sqlite;

internal abstract class OperationHandler<TRequest, T>
{
    /// <summary>Translates expected rejections into pipeline failures.</summary>
    public Result<T> Handle(TRequest request, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        try
        {
            return Result<T>.Success(Execute(request));
        }
        catch (ApiError error) when (error.GetType() == typeof(ApiError))
        {
            return Result<T>.Failure(new(error.Status, error.Message));
        }
    }

    /// <summary>Applies the operation within the current scope.</summary>
    protected abstract T Execute(TRequest request);
}

internal abstract class CommandHandler<TCommand, T> :
    OperationHandler<TCommand, T>, ICommandHandler<TCommand, T>
    where TCommand : ICommand<T>;

internal abstract class QueryHandler<TQuery, T> :
    OperationHandler<TQuery, T>, IQueryHandler<TQuery, T>
    where TQuery : IQuery<T>;
