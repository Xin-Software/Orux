using Microsoft.Data.Sqlite;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises the production writer independently of workflow scheduling.</summary>
public sealed class CommitTests
{
    /// <summary>Only explicitly recoverable operations signal a confirmed rollback.</summary>
    [Fact]
    public void RollbackRequiresOptInAndDiscardsChanges()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        var writer = new SqliteWriteContext(db);
        writer.Execute("CREATE TABLE sample(value INTEGER UNIQUE)");
        int delivered = 0;
        int Duplicate()
        {
            writer.AfterCommit(() => delivered++);
            writer.Execute("INSERT INTO sample VALUES(1)");
            return writer.Execute("INSERT INTO sample VALUES(1)");
        }

        Assert.Throws<SqliteException>(() => writer.Write(Duplicate));
        WriteRolledBackException failure = Assert.Throws<WriteRolledBackException>(
            () => writer.WriteRecoverable(Duplicate));
        Assert.IsType<SqliteException>(failure.InnerException);
        Assert.Equal(0L, writer.Scalar("SELECT count(*) FROM sample"));
        Assert.Equal(1, writer.Write(() => writer.Execute("INSERT INTO sample VALUES(1)")));
        Assert.Equal(0, delivered);
    }

    /// <summary>A commit error leaves the outcome unconfirmed.</summary>
    [Fact]
    public void CommitErrorDoesNotSignalRollback()
    {
        using var db = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        db.Open();
        var writer = new SqliteWriteContext(db);
        writer.Execute("CREATE TABLE parent(id INTEGER PRIMARY KEY)");
        writer.Execute(
            "CREATE TABLE child(id INTEGER REFERENCES parent(id) DEFERRABLE INITIALLY DEFERRED)");
        bool applied = false;
        int Insert()
        {
            int rows = writer.Execute("INSERT INTO child VALUES(1)");
            applied = true;
            return rows;
        }

        Assert.Throws<SqliteException>(() => writer.WriteRecoverable(Insert));
        Assert.True(applied);
    }

    /// <summary>Rollback discards hints. A failing hint cannot block another writer.</summary>
    [Fact]
    public async Task CommitSeparatesDeliveryFromTransactionLifetime()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        var writer = new SqliteWriteContext(db);
        writer.Execute("CREATE TABLE sample(value INTEGER)");
        int delivered = 0;
        int Abort()
        {
            writer.AfterCommit(() => delivered++);
            writer.Execute("INSERT INTO sample VALUES(1)");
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
            return writer.Execute("INSERT INTO sample VALUES(2)");
        }
        Task<int> first = Task.Run(() => writer.Write(Insert));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Task<object?> read = Task.Run(
                () => writer.Write(() => writer.Scalar("SELECT sum(value) FROM sample")));
            Assert.Equal(2L, await read.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            release.Set();
        }
        Assert.Equal(1, await first);
        Assert.Equal(1, delivered);
    }

    /// <summary>Nested previews discard writes, callbacks and revision changes.</summary>
    [Fact]
    public void PreviewRestoresOuterTransaction()
    {
        using var db = new SqliteConnection("Data Source=:memory:");
        db.Open();
        var writer = new SqliteWriteContext(db);
        writer.Execute("CREATE TABLE sample(value INTEGER)");
        int delivered = 0;
        void Preview()
        {
            writer.Execute("INSERT INTO sample VALUES(2)");
            writer.Changed("preview");
            writer.AfterCommit(() => delivered += 100);
        }
        writer.Write(() =>
        {
            writer.AfterCommit(() => delivered++);
            writer.Preview(() =>
            {
                Preview();
                writer.Preview(Preview);
                Assert.Equal(1, writer.Scalar<int>("SELECT count(*) FROM sample"));
            });
            Assert.Throws<InvalidOperationException>(() => writer.Preview(() =>
            {
                Preview();
                throw new InvalidOperationException();
            }));
            return writer.Execute("INSERT INTO sample VALUES(1)");
        });
        Assert.Equal(1, delivered);
        Assert.Equal(1, writer.Scalar<int>("SELECT sum(value) FROM sample"));
    }
}
