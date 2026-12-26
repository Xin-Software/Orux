using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed partial class DocumentRequests
{
    internal object MemoryRequest(string method, JsonElement p, string? grant) =>
        method switch
        {
            "memory/search" => queries.Get<FindNotesQuery, MemoryPage>(
                new FindNotesQuery(grant is { } id ? new GrantCaller(id) : null, new(
                    Fields.Text(p, "query", 256) ?? "",
                    Fields.Text(p, "runId", 64),
                    Fields.Number(p, "offset", 0)))).Value,
            "memory/forget" => documents.ForgetMemory(
                Protocol.Owner,
                Protocol.Id(p, "runId"),
                Fields.Number(p, "expectedRevision", -1)),
            "memory/save" => documents.SaveMemory(
                Protocol.Owner,
                Protocol.Id(p, "runId"),
                Fields.Text(p, "text", 2048) ?? throw new ApiError(422, "missing_text"),
                Fields.Number(p, "expectedRevision", -1)),
            _ => throw new RpcWire.RpcError(-32601, "method_not_found"),
        };
}
