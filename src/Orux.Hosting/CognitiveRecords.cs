using Orux.Application;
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

    private string Maintain(BrainReceipt item, string run, string method, string input)
    {
        JsonObject result;
        try
        {
            object change = documents.PersonalChange(item, run, method, input);
            result = RecordJson.Object(RecordJson.Encode(change));
        }
        catch (ApiError error)
        {
            result = new JsonObject { ["error"] = error.Message };
        }
        bool saved = result["error"] == null && result["revision"] != null;
        result["persisted"] = saved;
        if (!saved)
            result["error"] ??= "version_unconfirmed";
        if ((string?)result["error"] == "evidence_unavailable")
            result["correction"] = "Recall event:ID first. Cite exact returned event IDs.";
        if (DiscoveryEvents.Progressive && !saved)
            result["correction"] = (string?)result["error"] switch
            {
                "invalid_address" => "Cite one experience:NUMBER per source, without ranges.",
                "evidence_unavailable" => "Open the earlier exchange first. Cite its id.",
                "document_conflict" => "Open the document and use its latest revision.",
                _ => "Check the tool contract before retrying.",
            };
        return result.ToJsonString();
    }

    private string GraphCall(BrainReceipt item, string operation, string method, string input)
    {
        try
        {
            return commands.Send<GraphOperationCommand, string>(
                new GraphOperationCommand(item.RunId!, operation, method, input)).Require();
        }
        catch (System.Text.Json.JsonException)
        {
            return RecordJson.Encode(new { error = "invalid_memory" });
        }
    }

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
            if (DiscoveryEvents.Navigation && method is "read_memory" or "search_memory")
                return GraphCall(item, run, method, input);
            if (DiscoveryEvents.Unified && method is "retrieveGraph" or "remember" or "encode")
                return GraphCall(item, run, method, input);
            if (method == "research")
                return RecordJson.Encode(commands.Send<ResearchCommand, object>(
                    new ResearchCommand(run, item, input)).Require());
            if (DiscoveryEvents.Maintenance && DiscoveryEvents.IsDiscovery(item.EventId)
                && method is "remember" or "encode")
                return Maintain(item, run, method, input);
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
                procedureName = CueIndex.ProcedureMemory,
                procedureVersion = 1,
                payloadSchema = CueIndex.CueDefinition(
                    CueIndex.ProcedureMemory).Schema,
            };
            return RecordJson.Encode(response);
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return RecordJson.Encode(new { error = e.Message });
        }
    }
}
