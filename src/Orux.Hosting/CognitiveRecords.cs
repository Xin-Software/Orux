using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed partial class RecordOperations
{
    private string SubjectInput(BrainReceipt item, BrainSettings settings)
    {
        if (settings.HistoryLimit <= 0 || store.Activation.StimulusKind(item) != "operator")
            return "";
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        object[] turns = store.Conversation.RecentTurns(item, settings.HistoryLimit, limit / 3);
        if (turns.Length == 0)
            return "";
        JsonArray recent = JsonSerializer.SerializeToNode(turns, JsonSerializerOptions.Web)!
            .AsArray();
        foreach (JsonNode? turn in recent)
            turn!.AsObject().Remove("eventId");
        return Encode(new { recent, message = item.Text });
    }

    private string Orient(
        BrainReceipt item,
        BrainSettings settings,
        string subjectHint)
    {
        JsonObject view = Object(store.Stimuli.ActivationView(item));
        string kind = store.Activation.StimulusKind(item);
        view["stage"] = kind;
        AddPressureCues(view);
        string situation = item.Text;
        if (kind == "operator")
        {
            if (settings.HistoryLimit > 0)
            {
                string? previous = store.Attention.PreviousSubject(item.ConversationId);
                view["previous"] = previous;
                if (store.Attention.HasExplicitRoute(item.EventId))
                {
                    (string id, string objective) = store.Attention.RouteFocus(item);
                    view["route"] = id;
                    situation = $"{id} {objective} {item.Text}";
                }
                view["attention"] = JsonSerializer.SerializeToNode(
                    store.Attention.AttentionCues(previous),
                    JsonSerializerOptions.Web);
            }
            if (store.Limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null })
                view["continuation"] = item.Reason;
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                store.Tools.BudgetProgress(item),
                JsonSerializerOptions.Web);
            view["discoveries"] =
                JsonSerializer.SerializeToNode(store.Personal.PendingDiscoveries(item));
            view["attentionSignals"] = JsonSerializer.SerializeToNode(
                store.Discovery.DiscoverySignals(item),
                JsonSerializerOptions.Web);
        }
        foreach (string key in view.Where(
            pair => pair.Value is null or JsonArray { Count: 0 }).Select(pair => pair.Key).ToList())
            view.Remove(key);
        if (kind == "operator")
        {
            AddSubjectHint(view, subjectHint);
            AddExperience(view, item, situation, settings);
            if (settings.HistoryLimit > 0)
                AddDialogue(view, item, settings);
        }
        return view.ToJsonString();
    }

    private static void AddSubjectHint(JsonObject view, string? hint)
    {
        if (hint is { Length: > 0 and <= 256 } && !string.IsNullOrWhiteSpace(hint))
            view["subjectHint"] = hint.Trim();
    }

    private void AddDialogue(JsonObject view, BrainReceipt item, BrainSettings settings)
    {
        int turns = settings.HistoryLimit;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (store.Attention.DialogueAttention(item, settings) is { } cue
            && Capacity.SerializedSize(view) + Capacity.SerializedSize(cue) + 128 < limit)
            view["memoryLink"] = JsonSerializer.SerializeToNode(cue, JsonSerializerOptions.Web);
        int remaining = Math.Min(limit / 3, limit - Capacity.SerializedSize(view) - 64);
        object[] recent = store.Conversation.RecentTurns(item, turns, remaining);
        if (recent.Length > 0)
            view["recent"] = JsonSerializer.SerializeToNode(recent, JsonSerializerOptions.Web);
        remaining -= Capacity.SerializedSize(recent);
        object? checkpoint = store.Conversation.WorkingCheckpoint(item);
        if (checkpoint != null && Capacity.SerializedSize(checkpoint) + 32 < remaining)
        {
            view["workingState"] = JsonSerializer.SerializeToNode(checkpoint);
            remaining -= Capacity.SerializedSize(checkpoint) + 32;
        }
        object[] blocks = store.Conversation.Blocks(item, turns);
        if (blocks.Length > 0 && Capacity.SerializedSize(blocks) + 32 < remaining)
            view["conversationBlocks"] = JsonSerializer.SerializeToNode(
                blocks,
                JsonSerializerOptions.Web);
    }

    private void AddExperience(
        JsonObject view,
        BrainReceipt item,
        string situation,
        BrainSettings settings)
    {
        if (store.Discovery.Opportunities(item) is { } evidence)
            view["opportunities"] = JsonSerializer.SerializeToNode(
                evidence,
                JsonSerializerOptions.Web);
        string? subject = (string?)view["route"] ?? (string?)view["previous"];
        AddPredictions(view, item, subject);
        AddReminders(view, item, situation);
        if (settings.HistoryLimit > 0 && !view.ContainsKey("reminders"))
            AddComparison(view, item, item.Text, compact: true);
    }

    private void AddPredictions(JsonObject view, BrainReceipt item, string? subject)
    {
        object[] pending = store.Experiments.ActivePredictions(item, subject);
        int available = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes)
            - Capacity.SerializedSize(view) - 32;
        var predictions = new JsonArray();
        foreach (object record in pending)
        {
            JsonNode? value = JsonSerializer.SerializeToNode(record, JsonSerializerOptions.Web);
            if (Capacity.SerializedSize(predictions) + Capacity.SerializedSize(record) < available)
                predictions.Add(value);
        }
        if (predictions.Count > 0)
            view["predictions"] = predictions;
    }

    private string Investigate(BrainReceipt item, JsonObject request)
    {
        JsonObject page = Object(Encode(store.EvidenceQueries.Investigate(item, request)));
        string? excerpt = (string?)page["excerpt"];
        if (page["tools"] is JsonArray tools)
            excerpt = string.Join(' ', tools.Reverse().Select(tool => (string?)tool?["excerpt"]));
        if (!string.IsNullOrWhiteSpace(excerpt))
            AddReminders(page, item, excerpt);
        return page.ToJsonString();
    }

    private void AddComparison(
        JsonObject view,
        BrainReceipt item,
        string situation,
        bool compact = false)
    {
        object? sample = store.Effort.ComparableEffort(item, situation, compact: compact);
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (sample != null && Capacity.SerializedSize(view)
            + Capacity.SerializedSize(sample) + 32 <= limit)
            view[compact ? "similarRequests" : "comparableEffort"] = JsonSerializer.SerializeToNode(
                sample,
                JsonSerializerOptions.Web);
    }

    private void AddEffort(JsonObject view, BrainReceipt item)
    {
        if (view["reminders"] == null)
            return;
        object[] samples = store.Effort.ProcedureEffort(item);
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (samples.Length > 0 && Capacity.SerializedSize(view)
            + Capacity.SerializedSize(samples) + 32 <= limit)
            view["procedureEffort"] = JsonSerializer.SerializeToNode(
                samples,
                JsonSerializerOptions.Web);
    }

    private void AddReminders(JsonObject view, BrainReceipt item, string situation)
    {
        int available = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes)
            - Capacity.SerializedSize(view);
        List<MemoryQueries.Reminder> reminders = store.Memory.Reminders(item, situation, available);
        if (reminders.Count != 0)
            view["reminders"] = JsonSerializer.SerializeToNode(
                reminders,
                JsonSerializerOptions.Web);
    }

    private string Attend(BrainReceipt item, BrainSettings settings, JsonObject request)
    {
        if (settings.HistoryLimit == 0)
            return Encode(new { history = false });
        if (request["checkpoint"] is { } note)
        {
            long? revision = (long?)request["expectedRevision"];
            if (request.Count != (revision.HasValue ? 2 : 1))
                throw new ApiError(422, "checkpoint_requires_separate_call");
            return Encode(
                store.Conversation.DraftCheckpoint(item, note.GetValue<string>(), revision ?? 0));
        }
        if (request.ContainsKey("expectedRevision"))
            throw new ApiError(422, "checkpoint_required");
        if (request["search"] is { } search)
            return Encode(
                store.Attention.FindSubjects(
                    search.GetValue<string>(),
                    (long?)request["offset"] ?? 0));
        if (request["consult"] is { } consult)
            return Encode(
                store.Attention.ContextHistory(
                    Fields.Key(consult.GetValue<string>()),
                    (long?)request["after"] ?? 0,
                    (bool?)request["archive"] ?? false));
        object? attention = store.Stimuli.Attend(
            item,
            settings.HistoryLimit,
            (bool?)request["retain"] ?? true,
            (string?)request["contextId"],
            (string?)request["objective"]);
        if (attention == null)
            return Encode(null);
        JsonObject view = Object(Encode(attention));
        AddPredictions(view, item, (string?)view["id"]);
        AddReminders(view, item, $"{view["id"]} {view["objective"]}");
        return view.ToJsonString();
    }

    private async Task<string> Settle(BrainReceipt item, string input, string kind)
    {
        try
        {
            return await ValidateSettlement.Check(store.Activation, store.Beliefs, item, input, kind);
        }
        catch (ApiError error)
        {
            return Encode(new { disposition = "failed", reason = error.Message });
        }
    }

    private static readonly HashSet<string> ShapeErrors =
    [
        "invalid_learning_shape",
        "invalid_memory_payload",
        "invalid_cue_definition",
        "invalid_associations",
        "empty_memory_field",
    ];

    private async Task<string> Capability(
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
                return Encode(store.ResearchQueries.Research(run, item, input));
            if (method is "remember" or "encode" or "define")
                return Encode(documents.PersonalChange(item, run, method, input));
            JsonObject request = Object(input);
            if (method == "retrieveGraph")
                return await Recall(
                    item,
                    settings,
                    request,
                    evidenceOrder,
                    cancellation,
                    retrieve: true);
            return InvokeRecordTool(run, item, settings, method, request);
        }
        catch (ApiError e) when (method == "encode" && ShapeErrors.Contains(e.Message))
        {
            var response = new
            {
                error = e.Message,
                correction = "Choose finding, scope, uncertainty OR name, version, payload. "
                    + "Do not mix these forms. For a procedure use the payload schema below. "
                    + "For a revision include id and expectedRevision outside payload.",
                procedureName = MemoryQueries.ProcedureMemory,
                procedureVersion = 1,
                payloadSchema = MemoryQueries.CueDefinition(MemoryQueries.ProcedureMemory).Schema,
            };
            return Encode(response);
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return Encode(new { error = e.Message });
        }
    }

    private string InvokeRecordTool(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        JsonObject request) => method switch
        {
            "budget" => InspectResources(item, true),
            "progress" => InspectResources(item, false),
            "task" => Encode(store.Effort.BrainTask(item, request)),
            "attend" => Attend(item, settings, request),
            "investigate" => Investigate(item, request),
            "compact" or "retire" =>
                Encode(store.Attention.ManageFocus(item, request, method == "retire")),
            "compare" => Encode(store.Effort.RelatedExperiences(item, request)),
            "forecast" => DecisionContracts.Evidence(store.Stimuli.ActivationView(item), true),
            "predict" => Encode(
                store.Commitments.Predict(
                    new(item.RunId!),
                    new(JsonSerializer.SerializeToElement(request)))),
            _ => LearningTool(run, item, method, request),
        };

    private string LearningTool(
        string run,
        BrainReceipt item,
        string method,
        JsonObject request) => method switch
        {
            "interest" => Encode(store.Discovery.RequestInterest(item, request)),
            "reviewLink" => Encode(store.Discovery.Relate(item, request, assessed: true)),
            "relate" => Encode(store.Discovery.Relate(item, request)),
            "signal" => Encode(store.Discovery.Signal(item, request)),
            "explore" => Encode(store.ResearchQueries.Explore(run, item, request)),
            _ => throw new ApiError(422, "invalid_record_method"),
        };
}
