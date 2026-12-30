using Orux.Application;
using static Orux.Application.Ledger.ConversationAttention;
using Orux.Core;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class AttentionRecords(
    ICommandBus commands,
    IQueryBus queries,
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
                commands.Send<DraftCheckpointCommand, object>(
                    new(item, note.GetValue<string>(), revision ?? 0)).Require());
        }
        if (request.ContainsKey("expectedRevision"))
            throw new ApiError(422, "checkpoint_required");
        if (request["search"] is { } search)
            return RecordJson.Encode(
                queries.Get<FindSubjectsQuery, SubjectPage>(new FindSubjectsQuery(
                    search.GetValue<string>(),
                    (long?)request["offset"] ?? 0)).Require());
        if (request["consult"] is { } consult)
            return RecordJson.Encode(
                queries.Get<ContextHistoryQuery, HistoryPage>(
                    new ContextHistoryQuery(
                        Fields.Key(consult.GetValue<string>()),
                        (long?)request["after"] ?? 0,
                        (bool?)request["archive"] ?? false,
                        PendingOnly: false,
                        Current: null)).Require());
        object? attention = commands.Send<AttendCommand, object?>(
            new AttendCommand(
                item,
                settings.HistoryLimit,
                (bool?)request["retain"] ?? true,
                (string?)request["contextId"],
                (string?)request["objective"])).Require();
        if (attention == null)
            return RecordJson.Encode(null);
        JsonObject view = RecordJson.Object(RecordJson.Encode(attention));
        experience.AddPredictions(view, item, (string?)view["id"]);
        experience.AddReminders(view, item, $"{view["id"]} {view["objective"]}");
        return view.ToJsonString();
    }
}
