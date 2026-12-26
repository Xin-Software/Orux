using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class RecordTools(
    AttentionCommands focus,
    Commitments commitments,
    DiscoveryCommands discovery,
    EffortQueries effortQueries,
    ReferenceCommands references,
    BrainStimulus stimuli,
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
            "task" => RecordJson.Encode(effortQueries.BrainTask(item, request)),
            "attend" => attention.Attend(item, settings, request),
            "investigate" => experience.Investigate(item, request),
            "compact" or "retire" =>
                RecordJson.Encode(focus.ManageFocus(item, request, method == "retire")),
            "compare" => RecordJson.Encode(effortQueries.RelatedExperiences(item, request)),
            "forecast" => DecisionContracts.Evidence(stimuli.ActivationView(item), true),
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
            "reviewLink" => RecordJson.Encode(discovery.Relate(item, request, assessed: true)),
            "relate" => RecordJson.Encode(discovery.Relate(item, request)),
            "signal" => RecordJson.Encode(discovery.Signal(item, request)),
            "explore" => RecordJson.Encode(references.Explore(run, item, request)),
            _ => throw new ApiError(422, "invalid_record_method"),
        };
}
