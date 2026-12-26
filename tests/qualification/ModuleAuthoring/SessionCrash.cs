using System.Diagnostics;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Qualification;

// Temporary triggers on the qualification host's actual writer. No production
// switches, permanent triggers or substitute transaction boundaries.
internal sealed class SessionCrash(string point) : IOruxModule
{
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config) => services.AddHostedService(sp =>
             new Probe(sp.GetRequiredService<SqliteDatabase>(), point));

    public void RegisterActivities(ActivityRegistry registry)
    {
    }

    private sealed class Probe(SqliteDatabase store, string point) : IHostedService
    {
        private static void Crash()
        {
            Process.GetCurrentProcess().Kill();
            Thread.Sleep(Timeout.Infinite);
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object ledger = typeof(SqliteDatabase).GetField("storage", flags)!.GetValue(store)!;
            object writer = ledger.GetType().GetProperty("Writer", flags)!.GetValue(ledger)!;
            var db = (SqliteConnection)ledger.GetType().GetField("db", flags)!.GetValue(ledger)!;
            Action<Action> after = writer
                .GetType()
                .GetMethod("AfterCommit", flags)!
                .CreateDelegate<Action<Action>>(writer);
            db.CreateFunction(
                "session_crash",
                () =>
                {
                    if (point.StartsWith("after-", StringComparison.Ordinal))
                        after(Crash);
                    else
                        Crash();
                    return 0;
                });
            string boundary = point.Split('-', 2)[1] switch
            {
                "receipt" => "INSERT ON operation_receipts",
                "delivery" => "UPDATE OF consumed ON invocations WHEN new.consumed=1",
                "parallel" => "INSERT ON reconciled WHEN instr(new.source,'/')>0",
                "nested" =>
                    "INSERT ON reconciled WHEN new.source IN (SELECT child FROM "
                        + "invocations) AND new.destination NOT LIKE 'session/%'",
                "independent" =>
                    "INSERT ON reconciled WHEN new.source IN (SELECT child FROM "
                        + "invocations) AND new.destination LIKE 'session/%'",
                "publication" =>
                    "UPDATE OF state ON runs WHEN new.state='completed' AND new.session "
                        + "IS NOT NULL",
                "release" => "UPDATE OF holder ON checkouts WHEN new.holder IS NULL",
                "resume" => "UPDATE OF period ON contexts WHEN new.period>1",
                "cancel" => "UPDATE OF state ON runs WHEN new.state='cancelling'",
                _ => throw new ArgumentException(point),
            };
            using SqliteCommand sql = db.CreateCommand();
            sql.CommandText =
                $"CREATE TEMP TRIGGER crash_session BEFORE {boundary} BEGIN SELECT "
                    + "session_crash(); END";
            sql.ExecuteNonQuery();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
