using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Orux.Hosting;

internal sealed class LocalRecords(
    AttentionCommands focus,
    WorkflowCalls calls,
    Commitments commitments,
    DocumentRequests documents,
    CognitiveRecords cognition,
    HistoryRecords history,
    LearningRecords learning,
    RecallRecords recall)
{
    internal async Task<string> ExecuteLocal(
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
            "contexts" => RecordJson.Encode(focus.WorkingContexts()),
            "context-history" => ReadHistory(RecordJson.Object(input)),
            "search" =>
                RecordJson.Encode(await recall.Search(RecordJson.Object(input), cancellation)),
            "save" => RecordJson.Encode(
                documents.CommitLearning(
                    item,
                    JsonSerializer.Deserialize<JsonElement>(input),
                    null)),
            "candidates" => await recall.Candidates(
                RecordJson.Object(input),
                settings.RecallLimit,
                cancellation),
            "recall" => await recall.Recall(
                item,
                settings,
                RecordJson.Object(input),
                evidenceOrder,
                cancellation),
            "obligations" => RecordJson.Encode(
                commitments.RecordObligations(
                    item.RunId!,
                    JsonSerializer.Deserialize<JsonElement>(
                    input))),
            "history" =>
                await history.History(item, RecordJson.Object(input), settings, cancellation),
            "checkpoint" or "learn" or "replace" =>
                await learning.Learn(item, input, method == "replace", method == "checkpoint"),
            _ => await cognition.Capability(
                run,
                item,
                settings,
                method,
                input,
                evidenceOrder,
                cancellation),
        };
    }

    private string ReadHistory(JsonObject request) => RecordJson.Encode(
        focus.ContextHistory(
            Fields.Key((string?)request["contextId"]),
            (long?)request["after"] ?? 0,
            (bool?)request["archive"] ?? false));

    private string Catalogue(BrainReceipt item, BrainSettings settings)
    {
        if (!BrainInbox.IsOperatorEvent(item.EventId) || settings.HistoryLimit == 0)
            return "";
        if (focus.HasExplicitRoute(item.EventId))
            return "";
        string? previous = focus.PreviousSubject(item.ConversationId);
        List<AttentionCommands.Focus> contexts =
            focus.WorkingContexts(previous: previous);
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
        return RecordJson.Encode(
            new
            {
                stage = "attention",
                item.EventId,
                source = "operator",
                message = item.Text,
                item.ConversationId,
                previous,
                limits = focus.LimitsForAttention(),
                obligations = calls.OutstandingObligations(),
                contexts = candidates.Take(32),
                count = focus.SubjectCount(),
            });
    }

    private static string Preview(string cue) =>
        cue.Length <= 128 ? cue : string.Concat(cue.EnumerateRunes().Take(127)) + "…";
}
