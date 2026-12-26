using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BlockCommands(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<ExecutionQueries> getRecords,
    Func<RunCommands> getRuns,
    SessionCommands Sessions,
    ToolCommands Tools,
    bool captureEvidence) :
    ICheckpoints,
    IBlockState
{
    private WorkflowCalls Calls => getCalls();
    private ExecutionQueries Records => getRecords();
    private RunCommands Runs => getRuns();
}
