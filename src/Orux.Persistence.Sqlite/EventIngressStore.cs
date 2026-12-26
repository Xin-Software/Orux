namespace Orux.Persistence.Sqlite;

internal sealed partial class EventIngressStore(
    SqliteWriteContext writer,
    Func<SqliteRunLifecycle> getRuns)
{
    internal SqliteRunLifecycle Runs => getRuns();
}
