using Orux.Application;
using System.Text.Json;
using Orux.Core;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class RecordTools(
    ICommandBus commands,
    IQueryBus queries,
    PredictionRequests commitments,
    DiscoverySignals discovery,
    AttentionRecords attention,
    ExperienceRecords experience,
    ResourceInspection resources)
{
    internal string InvokeRecordTool(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        JsonObject request) => method switch
        {
            "budget" => resources.InspectResources(item, true),
            "progress" => resources.InspectResources(item, false),
            "task" => RecordJson.Encode(
                commands.Send<BrainTaskCommand, object>(new(item, request)).Require()),
            "attend" => attention.Attend(item, settings, request),
            "investigate" => experience.Investigate(item, request),
            "compact" or "retire" =>
                RecordJson.Encode(ManageFocus(item, request, method == "retire")),
            "compare" => RecordJson.Encode(commands.Send<RelatedExperiencesCommand, object?>(
                new RelatedExperiencesCommand(item, request)).Require()),
            "forecast" => DecisionContracts.Evidence(
                queries.Get<ActivationViewQuery, string>(new ActivationViewQuery(item)).Require(),
                true),
            "predict" => RecordJson.Encode(
                commitments.Predict(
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
            "interest" => RecordJson.Encode(discovery.RequestInterest(item, request)),
            "reviewLink" => RecordJson.Encode(commands.Send<RelateCommand, object>(
                new RelateCommand(item, request, Assessed: true)).Require()),
            "relate" => RecordJson.Encode(commands.Send<RelateCommand, object>(
                new RelateCommand(item, request, Assessed: false)).Require()),
            "signal" => RecordJson.Encode(discovery.Signal(item, request)),
            "explore" => RecordJson.Encode(commands.Send<ExploreCommand, object>(
                new ExploreCommand(run, item, request)).Require()),
            _ => throw new ApiError(422, "invalid_record_method"),
        };

    private object ManageFocus(BrainReceipt item, JsonObject request, bool retire)
    {
        string id = Fields.Key((string?)request["contextId"]);
        long expected = (long?)request["expectedRevision"]
            ?? throw new ApiError(422, "missing_revision");
        string level = retire ? "retired" : (string?)request["level"] ?? "condensed";
        if (!retire && level is not ("reduced" or "condensed"))
            throw new ApiError(422, "invalid_representation");
        string[] events = request["events"]?.Deserialize<string[]>() ?? [];
        string summary = (string?)request["summary"] ?? "";
        var replacement = new Replacement(id, expected, level, summary, events);
        _ = commands.Send<CommitLearningCommand, StoredDocument[]>(
            new CommitLearningCommand(item, [], replacement, null, null)).Require();
        return new { contextId = id, revision = expected + 1, level };
    }
}
