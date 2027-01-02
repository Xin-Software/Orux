using Orux.Application;
using System.Text.Json;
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
        IQueryBus queries = context.GetRequiredService<IQueryBus>();
        (BrainReceipt item, _, bool external) = queries.Get<
            ActivationQuery,
            (BrainReceipt Item, BrainSettings Settings, bool External)>(
                new ActivationQuery(context.ExecutionRunId())).Require();
        string kind = external ? "integration" : queries.Get<StimulusKindQuery, string>(
            new StimulusKindQuery(item)).Require();
        try
        {
            return (await Check(queries, item, input, kind), "valid");
        }
        catch (ApiError error)
        {
            string request = JsonSerializer.Serialize(
                new
                {
                    stage = "correction",
                    request = kind == "operator" ? item.Text : null,
                    kind,
                    reason = error.Message,
                    proposal = string.Concat(input.EnumerateRunes().Take(4096)),
                    obligation =
                        kind == "prediction" ?
                            context.GetRequiredService<CommitmentReviews>().ReviewDetails(
                        queries.Get<ExperimentReferenceQuery, string?>(
                            new ExperimentReferenceQuery(item)).Require() ?? item.EventId) : null,
                });
            return (request, "invalid");
        }
    }

    internal static async Task<string> Check(
        IQueryBus queries,
            BrainReceipt item,
        string input,
        string kind)
    {
        string value = DecisionContracts.Unwrap(input.Trim());
        if (kind == "prediction")
        {
            (string decision, string status) = await DecisionContracts.Judgement(
                value,
                queries.Get<HasObservationQuery, bool>(new HasObservationQuery(item)).Require());
            if (status != "valid" || JsonSerializer.Deserialize<JsonElement>(decision)
                .TryGetProperty("reflect", out _))
                throw new ApiError(422, "invalid_prediction_output");
            return decision;
        }
        if (kind == "consolidation")
        {
            _ = queries.Get<CheckCandidateQuery, string>(
                new CheckCandidateQuery(item.EventId, value)).Require();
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
