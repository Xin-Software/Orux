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
        CancellationToken cancellation,
        bool retrieve = false)
    {
        if (!retrieve && request["contextId"] is { } id)
            _ = commands.Send<SelectFocusCommand, bool>(
                new SelectFocusCommand(
                    item,
                    id.GetValue<string>(),
                    (string?)request["objective"])).Require();
        string query = NavigationQuery(item, request, retrieve);
        request["query"] = query;
        GraphMode mode = retrieve ? SearchMode(request) : GraphMode.Direct;
        if (mode == GraphMode.Expand)
            request["follow"] = false;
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
            order,
            retrieve,
            retrieve && SearchDialogue(request, evidenceOrder, order),
            mode);
        JsonObject evidence = RecordJson.Object(stimulus);
        PrepareEvidence(item, request, order, retrieve, evidence);
        if (retrieve && settings.RecallLimit > 0)
            evidence["assessments"] = JsonSerializer.SerializeToNode(
                queries.Get<FindAssessmentsQuery, List<Assessment>>(new(query)).Require(),
                JsonSerializerOptions.Web);
        if (retrieve && SearchDialogue(request, evidenceOrder, order))
            sources = sources.Union(AddExperience(evidence, item, settings, query)).ToArray();
        string result = evidence.ToJsonString();
        _ = commands.Send<RecordRecallCommand, bool>(new(item, result, sources)).Require();
        return result;
    }

    private static string NavigationQuery(BrainReceipt item, JsonObject request, bool retrieve)
    {
        string query = RecordJson.Query((string?)request["query"] ?? item.Text);
        if (!retrieve || !DiscoveryEvents.Progressive)
            return query;
        if (query.StartsWith("search:", StringComparison.Ordinal))
            return RecordJson.Query(query[7..].Trim());
        if (!query.StartsWith("open:", StringComparison.Ordinal))
            return query;
        request["follow"] = false;
        request["semantic"] = false;
        return RecordJson.Query(query[5..].Trim());
    }

    private IEnumerable<BrainEvidence> AddExperience(
        JsonObject evidence,
        BrainReceipt item,
        BrainSettings settings,
        string query)
    {
        if (ExperiencePolicy.Read(queries, item, settings, query) is not { } records)
            yield break;
        if (DiscoveryEvents.LocalIndex && evidence["documents"] is JsonArray matches)
            AddDirectory(matches, item, settings, query);
        JsonNode? value = JsonSerializer.SerializeToNode(records, JsonSerializerOptions.Web);
        evidence["experience"] = value;
        IEnumerable<JsonNode?> rows = value is JsonArray array
            ? array : Enumerable.Repeat(value, 1);
        foreach (JsonNode? row in rows)
            if (row?["runId"] is { } run && row["eventId"] is { } source)
                yield return new(run.GetValue<string>(), 1) { EventId = source.GetValue<string>() };
    }

    private void AddDirectory(
        JsonArray matches,
        BrainReceipt item,
        BrainSettings settings,
        string query)
    {
        Dictionary<string, long> selected = [];
        foreach (JsonObject match in matches.OfType<JsonObject>())
            selected[match["id"]!.GetValue<string>()] = (long)match["revision"]!;
        if (selected.Count == 0)
            return;
        object? data = ExperiencePolicy.Read(queries, item, settings, query, selected);
        if (data is not Dictionary<string, object> directory)
            return;
        foreach (JsonObject match in matches.OfType<JsonObject>())
        {
            if (!directory.TryGetValue(match["id"]!.GetValue<string>(), out object? fields))
                continue;
            JsonObject view = RecordJson.Object(RecordJson.Encode(fields));
            foreach ((string name, JsonNode? value) in view)
                match[name] = value?.DeepClone();
        }
    }

    private void PrepareEvidence(
        BrainReceipt item,
        JsonObject request,
        string order,
        bool retrieve,
        JsonObject evidence)
    {
        OrderEvidence(evidence, order);
        evidence["suggestedReflection"] = request["reflect"]?.DeepClone();
        if (retrieve)
        {
            string[] keep =
            [
                "memories", "beliefs", "documents", "ranking",
                "semanticComplete", "dialogue", "relationships",
            ];
            foreach (string key in evidence.Select(p => p.Key).Except(keep).ToArray())
                evidence.Remove(key);
        }
        else if (BrainInbox.IsOperatorEvent(item.EventId))
            evidence["procedures"] = JsonSerializer.SerializeToNode(
                procedures.Available(item),
                WorkflowDesign.Json);
    }

    private static GraphMode SearchMode(JsonObject request) =>
        request["name"] == null && ((bool?)request["follow"] ?? true)
            ? GraphMode.Expand : GraphMode.Direct;

    // A request can narrow the search scope that the workflow permits.

    private static bool SearchDialogue(JsonObject request, string policy, string order)
    {
        static bool Includes(string value) =>
            value.Split(',', StringSplitOptions.TrimEntries).Contains("dialogue");

        return request["name"] == null && Includes(policy) && Includes(order);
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
