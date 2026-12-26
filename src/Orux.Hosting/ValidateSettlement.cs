using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

/// <summary>Checks a callable disposition before routing to a tool-free correction.</summary>
public sealed class ValidateSettlement : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override async ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        SqliteDatabase store = context.GetRequiredService<SqliteDatabase>();
        (BrainReceipt item, _, bool external) = store.Brain.Activation(context.ExecutionRunId());
        string kind = external ? "integration" : store.Brain.StimulusKind(item);
        try
        {
            return (await Check(store, item, input, kind), "valid");
        }
        catch (ApiError error)
        {
            string request = JsonSerializer.Serialize(
                new
                {
                    stage = "correction",
                    kind,
                    reason = error.Message,
                    proposal = string.Concat(input.EnumerateRunes().Take(4096)),
                    obligation = kind == "prediction" ? store.Brain.ReviewDetails(
                        store.Learning.ExperimentReference(item) ?? item.EventId) : null,
                });
            return (request, "invalid");
        }
    }

    internal static async Task<string> Check(
        SqliteDatabase store,
        BrainReceipt item,
        string input,
        string kind)
    {
        string value = DecisionContracts.Unwrap(input.Trim());
        if (kind == "prediction")
        {
            (string decision, string status) = await DecisionContracts.Judgement(
                value,
                store.Brain.HasObservation(item));
            if (status != "valid" || JsonSerializer.Deserialize<JsonElement>(decision)
                .TryGetProperty("reflect", out _))
                throw new ApiError(422, "invalid_prediction_output");
            return decision;
        }
        if (kind == "consolidation")
        {
            store.Learning.CheckCandidate(item.EventId, value);
            return value;
        }
        BrainDisposition result = BrainDisposition.Read(value);
        if (value.StartsWith('{'))
            CheckFields(value);
        if (kind != "operator" && result.Obligations != null)
            throw new ApiError(403, "forbidden");
        if (kind == "integration" && result.State == "deferred")
            throw new ApiError(403, "grant_deferral_forbidden");
        return value;
    }

    private static void CheckFields(string value)
    {
        JsonElement body = JsonSerializer.Deserialize<JsonElement>(value);
        Fields.Object(body, "disposition", "reply", "obligations", "reason", "wake");
        if (!body.TryGetProperty("disposition", out _))
            throw new ApiError(422, "missing_disposition");
    }
}
