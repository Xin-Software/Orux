using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class AttentionRecords(
    AttentionCommands focus,
    SqliteConversation conversation,
    BrainStimulus stimuli,
    ExperienceRecords experience)
{
    internal string Attend(BrainReceipt item, BrainSettings settings, JsonObject request)
    {
        if (settings.HistoryLimit == 0)
            return RecordJson.Encode(new { history = false });
        if (request["checkpoint"] is { } note)
        {
            long? revision = (long?)request["expectedRevision"];
            if (request.Count != (revision.HasValue ? 2 : 1))
                throw new ApiError(422, "checkpoint_requires_separate_call");
            return RecordJson.Encode(
                conversation.DraftCheckpoint(item, note.GetValue<string>(), revision ?? 0));
        }
        if (request.ContainsKey("expectedRevision"))
            throw new ApiError(422, "checkpoint_required");
        if (request["search"] is { } search)
            return RecordJson.Encode(
                focus.FindSubjects(
                    search.GetValue<string>(),
                    (long?)request["offset"] ?? 0));
        if (request["consult"] is { } consult)
            return RecordJson.Encode(
                focus.ContextHistory(
                    Fields.Key(consult.GetValue<string>()),
                    (long?)request["after"] ?? 0,
                    (bool?)request["archive"] ?? false));
        object? attention = stimuli.Attend(
            item,
            settings.HistoryLimit,
            (bool?)request["retain"] ?? true,
            (string?)request["contextId"],
            (string?)request["objective"]);
        if (attention == null)
            return RecordJson.Encode(null);
        JsonObject view = RecordJson.Object(RecordJson.Encode(attention));
        experience.AddPredictions(view, item, (string?)view["id"]);
        experience.AddReminders(view, item, $"{view["id"]} {view["objective"]}");
        return view.ToJsonString();
    }
}
