using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

/// <summary>Accesses durable records under the authority of the current activation.</summary>
public sealed partial class AgentRecords : ModuleActivity<string, string>
{
    /// <summary>Gets or sets the operation pinned by the workflow author.</summary>
    [Input]
    public Input<string> Method { get; set; } = default!;

    /// <summary>Gets or sets the ordered categories for interleaved evidence selection.</summary>
    [Input]
    public Input<string> EvidenceOrder { get; set; } = default!;

    internal static BlockDescriptor Descriptor()
    {
        JsonElement text = JsonSerializer.SerializeToElement(new { type = "string" });
        var method = new ActivityField(
            "method",
            "String",
            JsonSerializer.SerializeToElement("catalogue"),
            1,
            48);
        var order = new ActivityField(
            "evidenceOrder",
            "String",
            JsonSerializer.SerializeToElement(""),
            0,
            32)
        { OmitWhenUnset = true };
        return new(
            "Agent records",
            [],
            ["done"],
            ["request"],
            ["result"],
            Configuration: [method, order],
            InputSchema: text,
            OutputSchema: text)
        { SupportsIsolation = true };
    }

    /// <inheritdoc/>
    protected override async ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        string result = await context.GetRequiredService<RecordOperations>().Execute(
            context.ExecutionRunId(),
            Method.Get(context)!,
            EvidenceOrder?.Get(context) ?? "",
            input,
            OperationTokens.Token(context));
        return (result, "done");
    }
}

internal sealed partial class RecordOperations(
    SqliteDatabase store,
    DocumentRequests documents,
    ProcedureChanges procedures)
{
    private static string Encode(object? value) =>
        JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    internal async Task<string> Execute(
        string run,
        string method,
        string evidenceOrder,
        string input,
        CancellationToken cancellation)
    {
        (BrainReceipt item, BrainSettings settings, bool external) = store.Activation.Activation(run);
        if (external && method == "settle")
            return await Settle(item, input, "integration");
        if (external)
            return Integration(method, input, item, settings);
        if (DiscoveryCommands.IsDiscovery(item.EventId))
        {
            string? result = await DiscoveryRecord(item, method, input);
            if (result != null)
                return result;
        }
        if (method == "subjectInput")
            return SubjectInput(item, settings);
        if (method == "orientSubject")
            return Orient(item, settings, input);
        if (method == "settle")
            return await Settle(item, input, store.Activation.StimulusKind(item));
        return await ExecuteLocal(run, item, settings, method, input, evidenceOrder, cancellation);
    }

    private async Task<string?> DiscoveryRecord(BrainReceipt item, string method, string input)
    {
        if (method == "settle" && store.Experiments.ExperimentReference(item) != null)
            return await Settle(item, input, "prediction");
        if (method == "settle" || !DiscoveryCommands.DiscoveryMethod(method))
            throw new ApiError(403, "discovery_forbidden");
        if (method is "history" or "discoveryGraph")
        {
            JsonObject view = Object(Encode(store.Discovery.DiscoveryView(item)));
            if (method == "discoveryGraph" && store.Discovery.LinkView(item) is { } graph)
                view["graph"] = Object(Encode(graph));
            AddPressureCues(view);
            string situation = $"{view["subject"]} {view["interest"]?["topic"]} "
                + view["message"];
            AddReminders(view, item, situation);
            AddEffort(view, item);
            if ((string?)view["message"] is { } message)
                AddComparison(view, item, message);
            return view.ToJsonString();
        }
        return null;
    }

    private async Task<string> ExecuteLocal(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        string input,
        string evidenceOrder,
        CancellationToken cancellation)
    {
        return method switch
        {
            "catalogue" => Catalogue(item, settings),
            "contexts" => Encode(store.Attention.WorkingContexts()),
            "context-history" => ReadHistory(Object(input)),
            "search" => Encode(await Search(Object(input), cancellation)),
            "save" => Encode(
                documents.CommitLearning(
                    item,
                    JsonSerializer.Deserialize<JsonElement>(input),
                    null)),
            "candidates" => await Candidates(Object(input), settings.RecallLimit, cancellation),
            "recall" => await Recall(item, settings, Object(input), evidenceOrder, cancellation),
            "obligations" => Encode(
                store.Commitments.RecordObligations(
                    item.RunId!,
                    JsonSerializer.Deserialize<JsonElement>(
                    input))),
            "history" => await History(item, Object(input), settings, cancellation),
            "checkpoint" or "learn" or "replace" =>
                await Learn(item, input, method == "replace", method == "checkpoint"),
            _ => await Capability(run, item, settings, method, input, evidenceOrder, cancellation),
        };
    }

    private string Integration(
        string method,
        string input,
        BrainReceipt item,
        BrainSettings settings) => method switch
        {
            "catalogue" or "history" or "subjectInput" => "",
            "orientSubject" or "recall" =>
                store.Stimuli.IntegrationStimulus(item, settings.HistoryLimit),
            "learn" or "checkpoint" => input,
            _ => throw new ApiError(403, "forbidden"),
        };

    private static JsonObject Object(string input) =>
        input.TrimStart().StartsWith('{') ? JsonNode.Parse(input)!.AsObject() : [];

    private string ReadHistory(JsonObject request) => Encode(
        store.Attention.ContextHistory(
            Fields.Key((string?)request["contextId"]),
            (long?)request["after"] ?? 0,
            (bool?)request["archive"] ?? false));

    private Task<DocumentMatches> Search(JsonObject request, CancellationToken cancellation) =>
        documents.RecallPersonal(
            (string?)request["query"] ?? throw new ApiError(422, "invalid_query"),
            cancellation,
            (bool?)request["semantic"] ?? true,
            (bool?)request["follow"] ?? true,
            (string?)request["name"]);

    private string Catalogue(BrainReceipt item, BrainSettings settings)
    {
        if (!BrainInbox.IsOperatorEvent(item.EventId) || settings.HistoryLimit == 0)
            return "";
        if (store.Attention.HasExplicitRoute(item.EventId))
            return "";
        string? previous = store.Attention.PreviousSubject(item.ConversationId);
        List<AttentionCommands.Focus> contexts =
            store.Attention.WorkingContexts(previous: previous);
        if (contexts.Count == 0)
            return "";
        string[] terms = Regex.Matches(item.Text, @"[\p{L}\p{N}]{3,64}")
            .Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(32).ToArray();
        var candidates = contexts.Select(
            c => new
            {
                c.Id,
                c.Objective,
                matches = terms.Where(
                    t => c.Objective.Contains(t, StringComparison.OrdinalIgnoreCase)
                        || c.Cue.Contains(t, StringComparison.OrdinalIgnoreCase)).ToArray(),
                cue = Preview(c.Cue),
                c.Level,
                c.Visits,
                c.LastUse,
                c.Intervening,
                c.Pending,
                c.DetailBytes,
                c.Responsibilities,
                c.Accesses,
            }).OrderByDescending(c => c.matches.Length).ThenByDescending(c => c.Id == previous);
        return Encode(
            new
            {
                stage = "attention",
                item.EventId,
                source = "operator",
                message = item.Text,
                item.ConversationId,
                previous,
                limits = store.Attention.LimitsForAttention(),
                obligations = store.Calls.OutstandingObligations(),
                contexts = candidates.Take(32),
                count = store.Attention.SubjectCount(),
            });
    }

    private async Task<string> Candidates(
        JsonObject request,
        int limit,
        CancellationToken cancellation)
    {
        string query = Query((string?)request["query"] ?? throw new ApiError(422, "invalid_query"));
        request["query"] = query;
        DocumentMatches matches = limit == 0 ? new([], false) : await Search(request, cancellation);
        return Encode(store.Memory.Candidates(query, matches, limit));
    }

    private async Task<string> Recall(
        BrainReceipt item,
        BrainSettings settings,
        JsonObject request,
        string evidenceOrder,
        CancellationToken cancellation,
        bool retrieve = false)
    {
        if (!retrieve && request["contextId"] is { } id)
            store.Attention.SelectFocus(item, id.GetValue<string>(), (string?)request["objective"]);
        string query = Query((string?)request["query"] ?? item.Text);
        request["query"] = query;
        GraphMode mode = retrieve ? SearchMode(request) : GraphMode.Direct;
        if (mode == GraphMode.Expand)
            request["follow"] = false;
        DocumentMatches matches = settings.RecallLimit == 0 ? new([], false)
            : await Search(request, cancellation);
        int turns = (int?)request["turns"] ?? settings.HistoryLimit;
        string order = (string?)request["evidenceOrder"] ?? evidenceOrder;
        (string stimulus, BrainEvidence[] sources) = store.Stimuli.RecallStimulus(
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
        JsonObject evidence = Object(stimulus);
        PrepareEvidence(item, request, order, retrieve, evidence);
        if (retrieve && settings.RecallLimit > 0)
            evidence["assessments"] = JsonSerializer.SerializeToNode(
                store.Discovery.FindAssessments(query),
                JsonSerializerOptions.Web);
        string result = evidence.ToJsonString();
        store.Memory.RecordRecall(item, result, sources);
        return result;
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

    private static string Preview(string cue) =>
        cue.Length <= 128 ? cue : string.Concat(cue.EnumerateRunes().Take(127)) + "…";

    private static string Query(string text)
    {
        if (text.Length <= 256)
            return text;
        return text[..(char.IsHighSurrogate(text[255]) ? 255 : 256)];
    }

    private async Task<string> History(
        BrainReceipt item,
        JsonObject request,
        BrainSettings settings,
        CancellationToken cancellation)
    {
        if (request["reflect"] is not { } id)
            return "";
        AttentionCommands.HistoryPage page = store.Attention.ContextHistory(
            id.GetValue<string>(),
            pendingOnly: true,
            current: item);
        object? current = store.Attention.CurrentExperience(item, page);
        DocumentMatches memories = settings.RecallLimit == 0 ? new([], false)
            : await documents.RecallPersonal(Query(page.Objective), cancellation);
        return Encode(
            new
            {
                stage = "reflection",
                source = "reflection",
                message = page.Objective,
                context = page,
                current,
                observations =
                    store.EvidenceQueries.ReflectionEvidence(page, current == null ? null : item),
                comparison = store.Effort.RelatedExperiences(item, request),
                review = current == null ? null : store.Commitments.ReviewDetails(item.EventId),
                evaluation = current == null ? null : (string?)request["evaluation"],
                explanation = current == null ? null : (string?)request["reply"],
                memories = memories.Items.Take(settings.RecallLimit),
                obligations = store.Calls.OutstandingObligations(),
            });
    }

    internal static string? OperationId(JsonObject request, bool replace)
    {
        if (request.Remove("operationId", out JsonNode? id))
            return "named:" + Fields.Key((string?)id);
        return replace ? null : "decision";
    }

    private async Task<string> Learn(
        BrainReceipt item,
        string input,
        bool replace,
        bool checkpoint = false)
    {
        JsonObject request = Object(input);
        if (!replace && !request.ContainsKey("disposition"))
            return input;
        string? operation = OperationId(request, replace);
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
            return Encode(saved);
        }
        if (BrainDisposition.Read(result).State != "handled")
            return result;
        if (procedure != null)
            await procedures.Revise(
                item,
                result,
                JsonSerializer.SerializeToElement(procedure));
        if (checkpoint && (learning != null || reflect))
            store.Journal.CheckpointDecision(item, result);
        if (learning != null)
            documents.CommitLearning(
                item,
                JsonSerializer.SerializeToElement(learning),
                null,
                operation);
        return result;
    }
}
