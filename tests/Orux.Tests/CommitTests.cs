using Microsoft.Data.Sqlite;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises the production writer independently of workflow scheduling.</summary>
public sealed class CommitTests
{
    /// <summary>Rollback discards hints. A failing hint cannot block another writer.</summary>
    [Fact]
    public async Task CommitSeparatesDeliveryFromTransactionLifetime()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        var writer = new SqliteWriteContext(db);
        writer.Exec("CREATE TABLE sample(value INTEGER)");
        int delivered = 0;
        int Abort()
        {
            writer.AfterCommit(() => delivered++);
            writer.Exec("INSERT INTO sample VALUES(1)");
            throw new InvalidOperationException();
        }
        Assert.Throws<InvalidOperationException>(() => writer.Write(Abort));

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        void Delay()
        {
            entered.SetResult();
            release.Wait(TimeSpan.FromSeconds(10));
            throw new InvalidOperationException();
        }
        int Insert()
        {
            writer.AfterCommit(Delay);
            writer.AfterCommit(() => delivered++);
            return writer.Exec("INSERT INTO sample VALUES(2)");
        }
        Task<int> first = Task.Run(() => writer.Write(Insert));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Task<object?> read = Task.Run(
                () => writer.Write(() => writer.Scalar("SELECT sum(value) FROM sample"))
            );
            Assert.Equal(2L, await read.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            release.Set();
        }
        Assert.Equal(1, await first);
        Assert.Equal(1, delivered);
    }
}
