using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class RecordTools(
    ICommandBus commands,
    IQueryBus queries,
    ConversationAttention focus,
    PromiseLedger commitments,
    DiscoveryCycle discovery,
    EffortHistory effortQueries,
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
            "compare" => RecordJson.Encode(queries.Get<RelatedExperiencesQuery, object?>(
                new RelatedExperiencesQuery(item, request)).Value),
            "forecast" => DecisionContracts.Evidence(
                queries.Get<ActivationViewQuery, string>(new ActivationViewQuery(item)).Value,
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
                new RelateCommand(item, request, Assessed: true)).Value),
            "relate" => RecordJson.Encode(commands.Send<RelateCommand, object>(
                new RelateCommand(item, request, Assessed: false)).Value),
            "signal" => RecordJson.Encode(discovery.Signal(item, request)),
            "explore" => RecordJson.Encode(commands.Send<ExploreCommand, object>(
                new ExploreCommand(run, item, request)).Value),
            _ => throw new ApiError(422, "invalid_record_method"),
        };
}
