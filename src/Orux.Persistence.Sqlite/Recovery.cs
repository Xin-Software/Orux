using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal Run InspectForOperator(string id)
    {
        lock (writer.Sync)
        {
            string owner = writer.Scalar("SELECT owner FROM runs WHERE id=$0", id) as string
                ?? throw new ApiError(404, "unknown_run");
            return Get(owner, id);
        }
    }
}
