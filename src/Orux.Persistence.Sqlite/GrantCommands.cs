using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class GrantCommands(
    SqliteWriteContext writer,
    Func<BrainOperations> getBrain,
    Catalog Catalog,
    Func<ToolCommands> getTools)
{
    private BrainOperations Brain => getBrain();
    private ToolCommands Tools => getTools();
}
