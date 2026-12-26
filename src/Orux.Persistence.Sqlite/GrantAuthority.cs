using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class GrantAuthority(
    SqliteWriteContext writer,
    Func<BrainPolicy> getPolicy,
    Catalog Catalog,
    Func<SqliteToolOperations> getTools)
{
    private BrainPolicy Policy => getPolicy();
    internal SqliteToolOperations Tools => getTools();
}
