using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteSessions(
    SqliteWriteContext writer,
    ActiveRunRegistry Active,
    Func<SqliteBlockState> getBlocks,
    Func<BrainProfiles> getProfiles,
    Func<WorkflowCalls> getCalls,
    Catalog Catalog,
    Func<SqliteRunLifecycle> getRuns,
    Func<SqliteToolOperations> getTools,
    SessionCheckouts checkouts) :
    ISessionStore
{
    private SqliteBlockState Blocks => getBlocks();
    private BrainProfiles Profiles => getProfiles();
    internal WorkflowCalls Calls => getCalls();
    private SqliteRunLifecycle Runs => getRuns();
    private SqliteToolOperations Tools => getTools();
}
