using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class RecallRecords(
    ICommandBus commands,
    IQueryBus queries,
    BrainStimulus stimuli,
    DocumentRequests documents,
    ProcedureChanges procedures)
{
    internal Task<DocumentMatches> Search(JsonObject request, CancellationToken cancellation) =>
        documents.RecallPersonal(
            (string?)request["query"] ?? throw new ApiError(422, "invalid_query"),
            cancellation,
            (bool?)request["semantic"] ?? true,
            (bool?)request["follow"] ?? true,
            (string?)request["name"]);

    internal async Task<string> Candidates(
        JsonObject request,
        int limit,
        CancellationToken cancellation)
    {
        string query =
            RecordJson.Query((string?)request["query"] ?? throw new ApiError(422, "invalid_query"));
        request["query"] = query;
        DocumentMatches matches = limit == 0 ? new([], false) : await Search(request, cancellation);
        return RecordJson.Encode(queries.Get<CandidatesQuery, object>(
            new CandidatesQuery(query, matches, limit)).Require());
    }

    internal async Task<string> Recall(
        BrainReceipt item,
        BrainSettings settings,
        JsonObject request,
        string evidenceOrder,
        CancellationToken cancellation)
    {
        if (request["contextId"] is { } id)
            _ = commands.Send<SelectFocusCommand, bool>(
                new SelectFocusCommand(
                    item,
                    id.GetValue<string>(),
                    (string?)request["objective"])).Require();
        string query = RecordJson.Query((string?)request["query"] ?? item.Text);
        request["query"] = query;
        DocumentMatches matches = settings.RecallLimit == 0 ? new([], false)
            : await Search(request, cancellation);
        int turns = (int?)request["turns"] ?? settings.HistoryLimit;
        string order = (string?)request["evidenceOrder"] ?? evidenceOrder;
        (string stimulus, BrainEvidence[] sources) = stimuli.RecallStimulus(
            item,
            query,
            matches,
            settings with { HistoryLimit = Math.Clamp(turns, 0, settings.HistoryLimit) },
            (string?)request["consult"],
            (bool?)request["retain"] ?? true,
            order);
        JsonObject evidence = RecordJson.Object(stimulus);
        OrderEvidence(evidence, order);
        evidence["suggestedReflection"] = request["reflect"]?.DeepClone();
        if (BrainInbox.IsOperatorEvent(item.EventId))
            evidence["procedures"] = JsonSerializer.SerializeToNode(
                procedures.Available(item),
                WorkflowDesign.Json);
        string result = evidence.ToJsonString();
        _ = commands.Send<RecordRecallCommand, bool>(new(item, result, sources)).Require();
        return result;
    }

    private static void OrderEvidence(JsonObject evidence, string order)
    {
        // Keep the category arrays and expose them to the model in the requested order.
        foreach (string category in order.Split(',', StringSplitOptions.TrimEntries))
        {
            string field = category switch
            {
                "document" => "documents",
                "note" => "memories",
                "belief" => "beliefs",
                "dialogue" => "dialogue",
                _ => "",
            };
            if (evidence.Remove(field, out JsonNode? records))
                evidence.Add(field, records);
        }
    }
}
