using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class ExperienceRecords(
    ICommandBus commands,
    IQueryBus queries,
    MemoryRecallIndex memories)
{
    internal void AddExperience(
        JsonObject view,
        BrainReceipt item,
        string situation,
        BrainSettings settings)
    {
        if (commands.Send<OpportunitiesCommand, object?>(
            new OpportunitiesCommand(item)).Value is { } evidence)
            view["opportunities"] = JsonSerializer.SerializeToNode(
                evidence,
                JsonSerializerOptions.Web);
        string? subject = (string?)view["route"] ?? (string?)view["previous"];
        AddPredictions(view, item, subject);
        AddReminders(view, item, situation);
        if (settings.HistoryLimit > 0 && !view.ContainsKey("reminders"))
            AddComparison(view, item, item.Text, compact: true);
    }

    internal void AddPredictions(JsonObject view, BrainReceipt item, string? subject)
    {
        object[] pending = queries.Get<ActivePredictionsQuery, object[]>(
            new ActivePredictionsQuery(item, subject)).Value;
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

    internal string Investigate(BrainReceipt item, JsonObject request)
    {
        JsonObject page = RecordJson.Object(RecordJson.Encode(queries.Get<InvestigateQuery, object>(
            new InvestigateQuery(item, request)).Value));
        string? excerpt = (string?)page["excerpt"];
        if (page["tools"] is JsonArray tools)
            excerpt = string.Join(' ', tools.Reverse().Select(tool => (string?)tool?["excerpt"]));
        if (!string.IsNullOrWhiteSpace(excerpt))
            AddReminders(page, item, excerpt);
        return page.ToJsonString();
    }

    internal void AddComparison(
        JsonObject view,
        BrainReceipt item,
        string situation,
        bool compact = false)
    {
        object? sample = queries.Get<ComparableEffortQuery, object?>(
            new ComparableEffortQuery(item, situation, Compact: compact, Search: false)).Value;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (sample != null && Capacity.SerializedSize(view)
            + Capacity.SerializedSize(sample) + 32 <= limit)
            view[compact ? "similarRequests" : "comparableEffort"] = JsonSerializer.SerializeToNode(
                sample,
                JsonSerializerOptions.Web);
    }

    internal void AddEffort(JsonObject view, BrainReceipt item)
    {
        if (view["reminders"] == null)
            return;
        object[] samples = queries.Get<ProcedureEffortQuery, object[]>(
            new ProcedureEffortQuery(item)).Value;
        int limit = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes);
        if (samples.Length > 0 && Capacity.SerializedSize(view)
            + Capacity.SerializedSize(samples) + 32 <= limit)
            view["procedureEffort"] = JsonSerializer.SerializeToNode(
                samples,
                JsonSerializerOptions.Web);
    }

    internal void AddReminders(JsonObject view, BrainReceipt item, string situation)
    {
        int available = Math.Min(Capacity.Current.RequestBytes, Capacity.Current.ValueBytes)
            - Capacity.SerializedSize(view);
        List<MemoryRecallIndex.Reminder> reminders = memories.Reminders(item, situation, available);
        if (reminders.Count != 0)
            view["reminders"] = JsonSerializer.SerializeToNode(
                reminders,
                JsonSerializerOptions.Web);
    }
}
