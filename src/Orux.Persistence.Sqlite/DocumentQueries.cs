using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentQueries(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<BrainOperations> getBrain,
    Catalog Catalog) :
    IRecordReader
{
    private BrainOperations Brain => getBrain();
}
