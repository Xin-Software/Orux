using Orux.Application;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class OrientationRecords(
    ICommandBus commands,
    IQueryBus queries,
    ExecutionLimits limits)
{
    internal string Orient(BrainReceipt item)
    {
        string kind = queries.Get<StimulusKindQuery, string>(new StimulusKindQuery(item)).Require();
        if (kind != "operator")
        {
            JsonObject stimulus = RecordJson.Object(queries.Get<ActivationViewQuery, string>(
                new ActivationViewQuery(item)).Require());
            stimulus["stage"] = kind;
            RecordJson.AddPressureCues(stimulus);
            return stimulus.ToJsonString();
        }

        var view = new JsonObject
        {
            ["version"] = 1,
            ["source"] = "operator",
            ["stage"] = kind,
            ["message"] = item.Text,
        };
        if (limits.Weekly is { OperatingTokens: not null } or { OperatingGbp: not null }
            && item.Reason != null)
            view["continuation"] = item.Reason;
        object? progress = queries.Get<BudgetProgressQuery, object?>(
            new BudgetProgressQuery(item)).Require();
        if (progress != null)
            view["budgetProgress"] = JsonSerializer.SerializeToNode(
                progress,
                JsonSerializerOptions.Web);
        ExperiencePolicy.AddDialogue(queries, commands, view, item);
        return view.ToJsonString();
    }
}
