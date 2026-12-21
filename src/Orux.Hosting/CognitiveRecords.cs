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
        AddPressureCues(view);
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
            if (store.Limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null })
                view["continuation"] = item.Reason;
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                store.BudgetProgress(item),
                JsonSerializerOptions.Web
            );
            view["discoveries"] = JsonSerializer.SerializeToNode(store.PendingDiscoveries(item));
            view["attentionSignals"] = JsonSerializer.SerializeToNode(
                store.DiscoverySignals(item),
                JsonSerializerOptions.Web
            );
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
        if (request["search"] is { } search)
            return Encode(
                store.FindSubjects(search.GetValue<string>(), (long?)request["offset"] ?? 0)
            );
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

    private async Task<string> Settle(BrainReceipt item, string input, string kind)
    {
        try
        {
            return await ValidateSettlement.Check(store, item, input, kind);
        }
        catch (ApiError error)
        {
            return Encode(new { disposition = "failed", reason = error.Message });
        }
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
        try
        {
            if (method == "research")
                return Encode(store.Research(run, item, input));
            if (method is "remember" or "encode" or "define")
                return Encode(documents.PersonalChange(item, run, method, input));
            JsonObject request = Object(input);
            if (method == "retrieve")
                return await Recall(item, settings, request, evidenceOrder, cancellation, true);
            return InvokeRecordTool(run, item, settings, method, request);
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return Encode(new { error = e.Message });
        }
    }

    private string InvokeRecordTool(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        JsonObject request
    ) => method switch
    {
        "budget" => InspectResources(item),
        "interest" => Encode(store.RequestInterest(item, request)),
        "signal" => Encode(store.Signal(item, request)),
        "explore" => Encode(store.Explore(run, item, request)),
        "attend" => Attend(item, settings, request),
        "investigate" => Encode(store.Investigate(item, request)),
        "compact" or "retire" =>
            Encode(store.ManageFocus(item, request, method == "retire")),
        "compare" => Encode(store.RelatedExperiences(item, request)),
        "forecast" => DecisionContracts.Evidence(store.ActivationView(item), true),
        "predict" => Encode(
            store.Predict(item.RunId!, JsonSerializer.SerializeToElement(request))
        ),
        _ => throw new ApiError(422, "invalid_record_method"),
    };
}
