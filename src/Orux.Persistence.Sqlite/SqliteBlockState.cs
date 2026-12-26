using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteBlockState(
    SqliteWriteContext writer,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<SqliteExecutionRecords> getRecords,
    Func<SqliteRunLifecycle> getRuns,
    SqliteSessions Sessions,
    SqliteToolOperations Tools,
    bool captureEvidence) :
    ICheckpoints,
    IBlockState
{
    internal WorkflowCalls Calls => getCalls();
    internal SqliteExecutionRecords Records => getRecords();
    internal SqliteRunLifecycle Runs => getRuns();
}
