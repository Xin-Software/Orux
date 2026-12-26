using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class DocumentQueries(
    SqliteWriteContext writer,
    GrantCommands Access,
    Func<Commitments> getCommitments,
    Catalog Catalog) :
    IRecordReader
{
    private Commitments Commitments => getCommitments();
}
