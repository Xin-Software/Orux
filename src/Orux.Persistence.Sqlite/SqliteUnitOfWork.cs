using Orux.Core.Messaging;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteUnitOfWork(SqliteWriteContext writer) : IUnitOfWork
{
    /// <inheritdoc />
    public Result<T> Execute<T>(Func<Result<T>> operation, CancellationToken cancellation) =>
        writer.Write(operation, result => result.Error == null, cancellation);
}
