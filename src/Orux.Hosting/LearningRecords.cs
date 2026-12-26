using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class LearningRecords(
    ICommandBus commands,
    DocumentRequests documents,
    ProcedureChanges procedures)
{
    internal async Task<string> Learn(
        BrainReceipt item,
        string input,
        bool replace,
        bool checkpoint = false)
    {
        JsonObject request = RecordJson.Object(input);
        if (!replace && !request.ContainsKey("disposition"))
            return input;
        string? operation = RecordJson.OperationId(request, replace);
        request.Remove("learning", out JsonNode? learning);
        bool reflect = request.Remove("reflect");
        if (!replace)
            request.Remove("compare");
        request.Remove("procedure", out JsonNode? procedure);
        string result = request.ToJsonString();
        if (replace)
        {
            if (procedure != null)
                throw new ApiError(403, "forbidden");
            StoredDocument[] saved = documents.CommitLearning(
                item,
                JsonSerializer.SerializeToElement(learning ?? new JsonArray()),
                JsonSerializer.SerializeToElement(request),
                operation);
            return RecordJson.Encode(saved);
        }
        if (BrainDisposition.Read(result).State != "handled")
            return result;
        if (procedure != null)
            await procedures.Revise(
                item,
                result,
                JsonSerializer.SerializeToElement(procedure));
        if (checkpoint && (learning != null || reflect))
            _ = commands.Send<CheckpointDecisionCommand, bool>(
                new CheckpointDecisionCommand(item, result)).Value;
        if (learning != null)
            documents.CommitLearning(
                item,
                JsonSerializer.SerializeToElement(learning),
                null,
                operation);
        return result;
    }
}
