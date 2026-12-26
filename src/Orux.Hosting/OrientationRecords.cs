using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class OrientationRecords(
    ActivationQueries activations,
    AttentionCommands focus,
    SqliteConversation conversation,
    DiscoveryCommands discovery,
    ExecutionLimits limits,
    PersonalLearning personal,
    BrainStimulus stimuli,
    ToolCommands operations,
    ExperienceRecords experience)
{
    internal string SubjectInput(BrainReceipt item, BrainSettings settings)
    {
        if (settings.HistoryLimit <= 0 || activations.StimulusKind(item) != "operator")
            return "";
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        object[] turns = conversation.RecentTurns(item, settings.HistoryLimit, limit / 3);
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
        JsonObject view = RecordJson.Object(stimuli.ActivationView(item));
        string kind = activations.StimulusKind(item);
        view["stage"] = kind;
        RecordJson.AddPressureCues(view);
        string situation = item.Text;
        if (kind == "operator")
        {
            if (settings.HistoryLimit > 0)
            {
                string? previous = focus.PreviousSubject(item.ConversationId);
                view["previous"] = previous;
                if (focus.HasExplicitRoute(item.EventId))
                {
                    (string id, string objective) = focus.RouteFocus(item);
                    view["route"] = id;
                    situation = $"{id} {objective} {item.Text}";
                }
                view["attention"] = JsonSerializer.SerializeToNode(
                    focus.AttentionCues(previous),
                    JsonSerializerOptions.Web);
            }
            if (limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null })
                view["continuation"] = item.Reason;
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                operations.BudgetProgress(item),
                JsonSerializerOptions.Web);
            view["discoveries"] =
                JsonSerializer.SerializeToNode(personal.PendingDiscoveries(item));
            view["attentionSignals"] = JsonSerializer.SerializeToNode(
                discovery.DiscoverySignals(item),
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
        int turns = settings.HistoryLimit;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (focus.DialogueAttention(item, settings) is { } cue
            && Capacity.SerializedSize(view) + Capacity.SerializedSize(cue) + 128 < limit)
            view["memoryLink"] = JsonSerializer.SerializeToNode(cue, JsonSerializerOptions.Web);
        int remaining = Math.Min(limit / 3, limit - Capacity.SerializedSize(view) - 64);
        object[] recent = conversation.RecentTurns(item, turns, remaining);
        if (recent.Length > 0)
            view["recent"] = JsonSerializer.SerializeToNode(recent, JsonSerializerOptions.Web);
        remaining -= Capacity.SerializedSize(recent);
        object? checkpoint = conversation.WorkingCheckpoint(item);
        if (checkpoint != null && Capacity.SerializedSize(checkpoint) + 32 < remaining)
        {
            view["workingState"] = JsonSerializer.SerializeToNode(checkpoint);
            remaining -= Capacity.SerializedSize(checkpoint) + 32;
        }
        object[] blocks = conversation.Blocks(item, turns);
        if (blocks.Length > 0 && Capacity.SerializedSize(blocks) + 32 < remaining)
            view["conversationBlocks"] = JsonSerializer.SerializeToNode(
                blocks,
                JsonSerializerOptions.Web);
    }
}
