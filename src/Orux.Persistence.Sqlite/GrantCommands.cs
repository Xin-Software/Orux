using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class GrantCommands(
    SqliteWriteContext writer,
    Func<BrainPolicy> getPolicy,
    Catalog Catalog,
    Func<ToolCommands> getTools)
{
    private BrainPolicy Policy => getPolicy();
    private ToolCommands Tools => getTools();
}
