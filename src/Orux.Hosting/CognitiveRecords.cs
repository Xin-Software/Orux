using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Hosting;

internal sealed partial class RecordOperations
{
    private string Orient(BrainReceipt item, BrainSettings settings)
    {
        JsonObject view = Object(store.ActivationView(item));
        string kind = store.StimulusKind(item);
        view["stage"] = kind;
        if (kind == "operator")
        {
            if (settings.HistoryLimit > 0)
            {
                string? previous = store.PreviousSubject(item.ConversationId);
                view["previous"] = previous;
                if (store.HasExplicitRoute(item.EventId))
                    view["route"] = store.RouteFocus(item).Id;
                view["attention"] = JsonSerializer.SerializeToNode(
                    store.AttentionCues(previous),
                    JsonSerializerOptions.Web
                );
            }
            view["discoveries"] = JsonSerializer.SerializeToNode(store.PendingDiscoveries(item));
        }
        foreach (string key in view.Where(
            pair => pair.Value is null or JsonArray { Count: 0 }
        ).Select(pair => pair.Key).ToList())
            view.Remove(key);
        return view.ToJsonString();
    }

    private string Attend(BrainReceipt item, BrainSettings settings, JsonObject request)
    {
        if (settings.HistoryLimit == 0)
            return Encode(new { history = false });
        if (request["consult"] is { } consult)
            return Encode(
                store.ContextHistory(
                    Fields.Key(consult.GetValue<string>()),
                    (long?)request["after"] ?? 0,
                    (bool?)request["archive"] ?? false
                )
            );
        return Encode(
            store.Attend(
                item,
                settings.HistoryLimit,
                (bool?)request["retain"] ?? true,
                (string?)request["contextId"],
                (string?)request["objective"]
            )
        );
    }

    private async Task<string> Settle(BrainReceipt item, string input)
    {
        if (store.StimulusKind(item) == "prediction")
        {
            (string decision, string status) = await DecisionContracts.Judgement(
                input,
                store.HasObservation(item)
            );
            return status == "valid" ? decision
                : """{"disposition":"failed","reason":"invalid_prediction_output"}""";
        }
        return await Learn(item, input, false, true);
    }

    private async Task<string> Capability(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        string input,
        string evidenceOrder,
        CancellationToken cancellation
    )
    {
        if (method == "orient")
            return Orient(item, settings);
        if (method == "settle")
            return await Settle(item, input);
        try
        {
            JsonObject request = Object(input);
            return method switch
            {
                "attend" => Attend(item, settings, request),
                "investigate" => Encode(store.Investigate(item, request)),
                "remember" or "encode" or "define" =>
                    Encode(documents.PersonalChange(item, run, method, input)),
                "compact" or "retire" =>
                    Encode(store.ManageFocus(item, request, method == "retire")),
                "compare" => Encode(store.RelatedExperiences(item, request)),
                "forecast" => DecisionContracts.Evidence(store.ActivationView(item), true),
                "predict" => Encode(
                    store.Predict(item.RunId!, JsonSerializer.SerializeToElement(request))
                ),
                "retrieve" =>
                    await Recall(item, settings, request, evidenceOrder, cancellation, true),
                _ => throw new ApiError(422, "invalid_record_method"),
            };
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return Encode(new { error = e.Message });
        }
    }
}
