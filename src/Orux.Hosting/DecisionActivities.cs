using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal static class DecisionActivities
{
    internal static void Register(ActivityRegistry activities)
    {
        activities.AddWorkflowActivity<AgentRecords>(AgentRecords.Descriptor());
        activities.AddWorkflowActivity<RouteExperiment>(
            Descriptor("Route experiment", "review", "ordinary"));
        activities.AddWorkflowActivity<AgentStimulus>(
            Descriptor(
                "Agent stimulus",
                "operator",
                "followup",
                "prediction",
                "consolidation",
                "integration"));
        activities.AddWorkflowActivity<ValidateSelection>(
            Descriptor("Validate selection", "valid", "invalid"));
        activities.AddWorkflowActivity<ValidateJudgement>(
            Descriptor("Validate judgement", "valid", "invalid"));
        activities.AddWorkflowActivity<ValidateSettlement>(
            Descriptor("Validate settlement", "valid", "invalid"));
        RecordServices.Register(activities.Services);
    }

    private static BlockDescriptor Descriptor(string kind, params string[] exits)
    {
        JsonElement text = JsonSerializer.SerializeToElement(new { type = "string" });
        return new(kind, [], exits, ["request"], ["result"], InputSchema: text, OutputSchema: text)
        { SupportsIsolation = true };
    }
}

/// <summary>Branches on the authenticated activation independently of model output.</summary>
public sealed class AgentStimulus : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        IQueryBus queries = context.GetRequiredService<IQueryBus>();
        (BrainReceipt item, _, bool external) = queries.Get<
            ActivationQuery,
            (BrainReceipt Item, BrainSettings Settings, bool External)>(
                new ActivationQuery(context.ExecutionRunId())).Value;
        string kind = external ? "integration" : queries.Get<StimulusKindQuery, string>(
            new StimulusKindQuery(item)).Value;
        string evidence = kind switch
        {
            "operator" => DecisionContracts.Conversation(input),
            "prediction" => DecisionContracts.Evidence(input, true),
            "consolidation" => DecisionContracts.Evidence(input, false),
            _ => input,
        };
        return ValueTask.FromResult((evidence, kind));
    }
}

/// <summary>Validates a proposed attention selection without selecting a context.</summary>
public sealed class ValidateSelection : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input) => DecisionContracts.Selection(input);
}

/// <summary>Converts a judgement to a disposition without settling the review.</summary>
public sealed class ValidateJudgement : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        IQueryBus queries = context.GetRequiredService<IQueryBus>();
        BrainReceipt item =
            queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(context.ExecutionRunId())).Value.Item;
        return DecisionContracts.Judgement(input, queries.Get<HasObservationQuery, bool>(
            new HasObservationQuery(item)).Value);
    }
}

/// <summary>Isolates a queued experiment from ordinary Discovery tools.</summary>
public sealed class RouteExperiment : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input)
    {
        IQueryBus queries = context.GetRequiredService<IQueryBus>();
        BrainReceipt item =
            queries.Get<
                ActivationQuery,
                (BrainReceipt Item, BrainSettings Settings, bool External)>(
                    new ActivationQuery(context.ExecutionRunId())).Value.Item;
        if (queries.Get<ExperimentReferenceQuery, string?>(new ExperimentReferenceQuery(item)).Value
            is not string reference)
            return ValueTask.FromResult((input, "ordinary"));
        string evidence = JsonSerializer.Serialize(
            new
            {
                stage = "prediction",
                source = "discovery",
                eventId = reference,
                obligation = context.GetRequiredService<PromiseLedger>().ReviewDetails(reference),
            });
        return ValueTask.FromResult((evidence, "review"));
    }
}
