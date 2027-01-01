using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class OrientationRecords(
    ICommandBus commands,
    IQueryBus queries,
    ExecutionLimits limits)
{
    internal string Orient(BrainReceipt item, BrainSettings settings)
    {
        JsonObject view = RecordJson.Object(queries.Get<ActivationViewQuery, string>(
            new ActivationViewQuery(item)).Require());
        string kind = queries.Get<StimulusKindQuery, string>(new StimulusKindQuery(item)).Require();
        view["stage"] = kind;
        RecordJson.AddPressureCues(view);
        if (kind == "operator")
        {
            if (settings.HistoryLimit > 0)
                AddRoute(view, item);
            if (limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null })
                view["continuation"] = item.Reason;
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                queries.Get<BudgetProgressQuery, object?>(new BudgetProgressQuery(item)).Require(),
                JsonSerializerOptions.Web);
        }
        foreach (string key in view.Where(
            pair => pair.Value is null or JsonArray { Count: 0 }).Select(pair => pair.Key).ToList())
            view.Remove(key);
        if (kind == "operator" && settings.HistoryLimit > 0)
            ExperiencePolicy.AddDialogue(queries, commands, view, item, settings);
        return view.ToJsonString();
    }

    private void AddRoute(JsonObject view, BrainReceipt item)
    {
        if (!queries.Get<HasExplicitRouteQuery, bool>(
            new HasExplicitRouteQuery(item.EventId)).Require())
            return;
        (string id, string objective) = queries.Get<RouteFocusQuery, (string Id, string Objective)>(
            new RouteFocusQuery(item)).Require();
        view["route"] = id;
        view["objective"] = objective;
    }
}
