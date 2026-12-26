using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SessionCommands(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    Func<BlockCommands> getBlocks,
    Func<BrainProfiles> getProfiles,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<RunCommands> getRuns,
    Func<ToolCommands> getTools,
    SessionCheckouts checkouts) :
    ISessionStore
{
    private BlockCommands Blocks => getBlocks();
    private BrainProfiles Profiles => getProfiles();
    private WorkflowCalls Calls => getCalls();
    private RunCommands Runs => getRuns();
    private ToolCommands Tools => getTools();
}
