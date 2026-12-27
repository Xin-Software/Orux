using Orux.Application;
using Xin.Libs.Results;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteUnitOfWork(SqliteWriteContext writer) : ILedgerTransaction
{
    /// <inheritdoc />
    public Result<T> Execute<T>(
        Func<Result<T>> operation,
        CancellationToken cancellation,
        bool recoverable) =>
        writer.Write(operation, result => result.IsSuccess, cancellation, recoverable);
}
