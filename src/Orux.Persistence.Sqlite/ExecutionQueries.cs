using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ExecutionQueries(
    SqliteWriteContext writer,
    BlockCommands Blocks,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    ExecutionLimits Limits,
    Func<RunCommands> getRuns,
    SqliteAccounting accounting) :
    IExecutionRecords
{
    private WorkflowCalls Calls => getCalls();
    private RunCommands Runs => getRuns();
}
