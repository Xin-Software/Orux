using Orux.Application;
using Orux.Core;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class RecordOperations(
    ICommandBus commands,
    IQueryBus queries,
    ExperienceRecords experience,
    LocalRecords local,
    OrientationRecords orientation)
{
    internal async Task<string> Execute(
        string run,
        string method,
        string evidenceOrder,
        string input,
        CancellationToken cancellation)
    {
        (BrainReceipt item, BrainSettings settings, bool external) = queries.Get<
            ActivationQuery,
            (BrainReceipt Item, BrainSettings Settings, bool External)>(
                new ActivationQuery(run)).Require();
        if (external && method == "settle")
            return await Settle(item, input, "integration");
        if (external)
            return Integration(method, input, item, settings);
        if (DiscoveryEvents.IsDiscovery(item.EventId))
        {
            string? result = await DiscoveryRecord(item, method, input);
            if (result != null)
                return result;
        }
        if (method == "subjectInput")
            return orientation.SubjectInput(item, settings);
        if (method == "orientSubject")
            return orientation.Orient(item, settings, input);
        if (method == "settle")
            return await Settle(item, input, queries.Get<StimulusKindQuery, string>(
                new StimulusKindQuery(item)).Require());
        return await local.ExecuteLocal(
            run,
            item,
            settings,
            method,
            input,
            evidenceOrder,
            cancellation);
    }

    private async Task<string?> DiscoveryRecord(BrainReceipt item, string method, string input)
    {
        if (method == "settle" && queries.Get<ExperimentReferenceQuery, string?>(
            new ExperimentReferenceQuery(item)).Require() != null)
            return await Settle(item, input, "prediction");
        if (method == "settle" || !DiscoveryConfiguration.DiscoveryMethod(method))
            throw new ApiError(403, "discovery_forbidden");
        if (method is "history" or "discoveryGraph")
        {
            JsonObject view = RecordJson.Object(
                RecordJson.Encode(commands.Send<DiscoveryViewCommand, object>(
                    new DiscoveryViewCommand(item)).Require()));
            if (method == "discoveryGraph" && queries.Get<LinkViewQuery, object?>(
                new LinkViewQuery(item)).Require() is { } graph)
                view["graph"] = RecordJson.Object(RecordJson.Encode(graph));
            RecordJson.AddPressureCues(view);
            string situation = $"{view["subject"]} {view["interest"]?["topic"]} "
                + view["message"];
            experience.AddReminders(view, item, situation);
            experience.AddEffort(view, item);
            if ((string?)view["message"] is { } message)
                experience.AddComparison(view, item, message);
            return view.ToJsonString();
        }
        return null;
    }

    private string Integration(
        string method,
        string input,
        BrainReceipt item,
        BrainSettings settings) => method switch
        {
            "catalogue" or "history" or "subjectInput" => "",
            "orientSubject" or "recall" =>
                queries.Get<IntegrationStimulusQuery, string>(
                    new IntegrationStimulusQuery(item, settings.HistoryLimit)).Require(),
            "learn" or "checkpoint" => input,
            _ => throw new ApiError(403, "forbidden"),
        };

    private async Task<string> Settle(BrainReceipt item, string input, string kind)
    {
        try
        {
            return await ValidateSettlement.Check(queries, item, input, kind);
        }
        catch (ApiError error)
        {
            return RecordJson.Encode(new { disposition = "failed", reason = error.Message });
        }
    }
}
