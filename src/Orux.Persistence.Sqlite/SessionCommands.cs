using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SessionCommands(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    Func<BlockCommands> getBlocks,
    Func<BrainOperations> getBrain,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<RunCommands> getRuns,
    Func<ToolCommands> getTools,
    SessionCheckouts checkouts) :
    ISessionStore
{
    private BlockCommands Blocks => getBlocks();
    private BrainOperations Brain => getBrain();
    private WorkflowCalls Calls => getCalls();
    private RunCommands Runs => getRuns();
    private ToolCommands Tools => getTools();
}
