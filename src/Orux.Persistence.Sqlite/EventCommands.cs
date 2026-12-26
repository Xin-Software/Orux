using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class EventCommands(
    SqliteWriteContext writer,
    Func<RunCommands> getRuns)
{
    private RunCommands Runs => getRuns();
}
