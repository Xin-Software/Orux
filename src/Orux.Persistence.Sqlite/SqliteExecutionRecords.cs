using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteExecutionRecords(
    SqliteWriteContext writer,
    SqliteBlockState Blocks,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    ExecutionLimits Limits,
    Func<SqliteRunLifecycle> getRuns,
    SqliteAccounting accounting) :
    IExecutionRecords
{
    internal WorkflowCalls Calls => getCalls();
    internal SqliteRunLifecycle Runs => getRuns();
}
