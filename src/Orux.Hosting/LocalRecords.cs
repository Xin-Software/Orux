using Orux.Application;
using static Orux.Persistence.Sqlite.ConversationAttention;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed partial class LocalRecords(
    ICommandBus commands,
    IQueryBus queries,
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
            "contexts" => RecordJson.Encode(queries.Get<WorkingContextsQuery, List<Focus>>(
                new WorkingContextsQuery()).Value),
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
                commands.Send<RecordObligationsCommand, object[]>(
                    new RecordObligationsCommand(
                        item.RunId!,
                        JsonSerializer.Deserialize<JsonElement>(
                    input))).Value),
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
        queries.Get<ContextHistoryQuery, HistoryPage>(
            new ContextHistoryQuery(
                Fields.Key((string?)request["contextId"]),
                (long?)request["after"] ?? 0,
                (bool?)request["archive"] ?? false,
                PendingOnly: false,
                Current: null)).Value);
}
