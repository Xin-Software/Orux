using Orux.Application;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class CognitiveRecords(
    ICommandBus commands,
    DocumentRequests documents,
    RecallRecords recall,
    RecordTools tools)
{
    private static readonly HashSet<string> ShapeErrors =
    [
        "invalid_learning_shape",
        "invalid_memory_payload",
        "invalid_cue_definition",
        "invalid_associations",
        "empty_memory_field",
    ];

    internal async Task<string> Capability(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        string input,
        string evidenceOrder,
        CancellationToken cancellation)
    {
        try
        {
            if (method == "research")
                return RecordJson.Encode(commands.Send<ResearchCommand, object>(
                    new ResearchCommand(run, item, input)).Value);
            if (method is "remember" or "encode" or "define")
                return RecordJson.Encode(documents.PersonalChange(item, run, method, input));
            JsonObject request = RecordJson.Object(input);
            if (method == "retrieveGraph")
                return await recall.Recall(
                    item,
                    settings,
                    request,
                    evidenceOrder,
                    cancellation,
                    retrieve: true);
            return tools.InvokeRecordTool(run, item, settings, method, request);
        }
        catch (ApiError e) when (method == "encode" && ShapeErrors.Contains(e.Message))
        {
            var response = new
            {
                error = e.Message,
                correction = "Choose finding, scope, uncertainty OR name, version, payload. "
                    + "Do not mix these forms. For a procedure use the payload schema below. "
                    + "For a revision include id and expectedRevision outside payload.",
                procedureName = MemoryRecallIndex.ProcedureMemory,
                procedureVersion = 1,
                payloadSchema = MemoryRecallIndex.CueDefinition(
                    MemoryRecallIndex.ProcedureMemory).Schema,
            };
            return RecordJson.Encode(response);
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return RecordJson.Encode(new { error = e.Message });
        }
    }
}
