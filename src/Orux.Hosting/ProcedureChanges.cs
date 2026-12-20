using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class ProcedureChanges(RunStore store, WorkflowLibrary library)
{
    internal object Available(BrainReceipt item) => store.AvailableProcedures(item.RunId!);

    internal async Task Revise(BrainReceipt item, JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object
            || Fields.Text(request, "id", 64) is not string id)
            throw new ApiError(422, "invalid_procedure");
        string grant = store.ProcedureGrant(item.RunId!, id);
        await library.Manage("revise", request, Protocol.Owner, grant, item.RunId);
    }
}
