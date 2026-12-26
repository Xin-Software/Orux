using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BudgetQueries(
    SqliteWriteContext writer,
    Catalog Catalog,
    ExecutionLimits Limits,
    SqliteAccounting accounting) : Orux.Core.Messaging.IObjectiveQueue
{

}
