using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class OrientationRecords(
    ICommandBus commands,
    IQueryBus queries,
    ExecutionLimits limits,
    ExperienceRecords experience)
{
    internal string SubjectInput(BrainReceipt item, BrainSettings settings)
    {
        if (settings.HistoryLimit <= 0 || queries.Get<StimulusKindQuery, string>(
            new StimulusKindQuery(item)).Require() != "operator")
            return "";
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        object[] turns = queries.Get<RecentTurnsQuery, object[]>(
            new RecentTurnsQuery(item, settings.HistoryLimit, limit / 3)).Require();
        if (turns.Length == 0)
            return "";
        JsonArray recent = JsonSerializer.SerializeToNode(turns, JsonSerializerOptions.Web)!
            .AsArray();
        foreach (JsonNode? turn in recent)
            turn!.AsObject().Remove("eventId");
        return RecordJson.Encode(new { recent, message = item.Text });
    }

    internal string Orient(
        BrainReceipt item,
        BrainSettings settings,
        string subjectHint)
    {
        JsonObject view = RecordJson.Object(queries.Get<ActivationViewQuery, string>(
            new ActivationViewQuery(item)).Require());
        string kind = queries.Get<StimulusKindQuery, string>(new StimulusKindQuery(item)).Require();
        view["stage"] = kind;
        RecordJson.AddPressureCues(view);
        string situation = item.Text;
        if (kind == "operator")
        {
            if (settings.HistoryLimit > 0)
            {
                string? previous = queries.Get<PreviousSubjectQuery, string?>(
                    new PreviousSubjectQuery(item.ConversationId)).Require();
                view["previous"] = previous;
                if (queries.Get<HasExplicitRouteQuery, bool>(
                    new HasExplicitRouteQuery(item.EventId)).Require())
                {
                    (string id, string objective) = queries.Get<
                        RouteFocusQuery,
                        (string Id, string Objective)>(new RouteFocusQuery(item)).Require();
                    view["route"] = id;
                    situation = $"{id} {objective} {item.Text}";
                }
                view["attention"] = JsonSerializer.SerializeToNode(
                    queries.Get<AttentionCuesQuery, object>(new(previous)).Require(),
                    JsonSerializerOptions.Web);
            }
            if (limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null })
                view["continuation"] = item.Reason;
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                queries.Get<BudgetProgressQuery, object?>(new BudgetProgressQuery(item)).Require(),
                JsonSerializerOptions.Web);
            view["discoveries"] =
                JsonSerializer.SerializeToNode(queries.Get<PendingDiscoveriesQuery, object>(
                    new PendingDiscoveriesQuery(item)).Require());
            view["attentionSignals"] = JsonSerializer.SerializeToNode(
                commands.Send<DiscoverySignalsCommand, object>(
                    new DiscoverySignalsCommand(item)).Require(),
                JsonSerializerOptions.Web);
        }
        foreach (string key in view.Where(
            pair => pair.Value is null or JsonArray { Count: 0 }).Select(pair => pair.Key).ToList())
            view.Remove(key);
        if (kind == "operator")
        {
            AddSubjectHint(view, subjectHint);
            experience.AddExperience(view, item, situation, settings);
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
        if (ExperiencePolicy.Read(queries, item, settings) is { } transcript)
        {
            view["experience"] = JsonSerializer.SerializeToNode(
                transcript,
                JsonSerializerOptions.Web);
            if (DiscoveryEvents.Navigation && view["experience"] is JsonObject context)
                _ = commands.Send<GraphOperationCommand, string>(
                    new GraphOperationCommand(
                        item.RunId!,
                        item.RunId!,
                        "directory",
                        context.ToJsonString())).Require();
            return;
        }
        int turns = settings.HistoryLimit;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (queries.Get<DialogueAttentionQuery, DialogueCue?>(
            new DialogueAttentionQuery(item, settings)).Require() is { } cue
            && Capacity.SerializedSize(view) + Capacity.SerializedSize(cue) + 128 < limit)
            view["memoryLink"] = JsonSerializer.SerializeToNode(cue, JsonSerializerOptions.Web);
        int remaining = Math.Min(limit / 3, limit - Capacity.SerializedSize(view) - 64);
        object[] recent = queries.Get<RecentTurnsQuery, object[]>(
            new RecentTurnsQuery(item, turns, remaining)).Require();
        if (recent.Length > 0)
            view["recent"] = JsonSerializer.SerializeToNode(recent, JsonSerializerOptions.Web);
        remaining -= Capacity.SerializedSize(recent);
        object? checkpoint = queries.Get<WorkingCheckpointQuery, object?>(
            new WorkingCheckpointQuery(item)).Require();
        if (checkpoint != null && Capacity.SerializedSize(checkpoint) + 32 < remaining)
        {
            view["workingState"] = JsonSerializer.SerializeToNode(checkpoint);
            remaining -= Capacity.SerializedSize(checkpoint) + 32;
        }
        object[] blocks = queries.Get<BlocksQuery, object[]>(new(item, turns)).Require();
        if (blocks.Length > 0 && Capacity.SerializedSize(blocks) + 32 < remaining)
            view["conversationBlocks"] = JsonSerializer.SerializeToNode(
                blocks,
                JsonSerializerOptions.Web);
    }
}
