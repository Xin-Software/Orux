using System.Text.Json;
using Elsa.Features.Services;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal static class DecisionActivities
{
    internal static void Register(IModule elsa)
    {
        elsa.AddWorkflowActivity<AgentRecords>(AgentRecords.Descriptor());
        elsa.AddWorkflowActivity<RouteExperiment>(
            Descriptor("Route experiment", "review", "ordinary")
        );
        elsa.AddWorkflowActivity<AgentStimulus>(
            Descriptor(
                "Agent stimulus",
                "operator",
                "followup",
                "prediction",
                "consolidation",
                "integration"
            )
        );
        elsa.AddWorkflowActivity<ValidateSelection>(
            Descriptor("Validate selection", "valid", "invalid")
        );
        elsa.AddWorkflowActivity<ValidateJudgement>(
            Descriptor("Validate judgement", "valid", "invalid")
        );
        elsa.AddWorkflowActivity<ValidateSettlement>(
            Descriptor("Validate settlement", "valid", "invalid")
        );
        elsa.Services.AddSingleton<RecordOperations>();
        elsa.Services.AddSingleton<ProcedureChanges>();
    }

    private static BlockDescriptor Descriptor(string kind, params string[] exits)
    {
        JsonElement text = JsonSerializer.SerializeToElement(new { type = "string" });
        return new(kind, [], exits, ["request"], ["result"], InputSchema: text, OutputSchema: text)
        { SupportsIsolation = true };
    }
}

/// <summary>Branches on the authenticated activation independently of model output.</summary>
[Activity("Orux")]
public sealed class AgentStimulus : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    )
    {
        RunStore store = context.GetRequiredService<RunStore>();
        (BrainReceipt item, _, bool external) = store.Activation(context.ExecutionRunId());
        string kind = external ? "integration" : store.StimulusKind(item);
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
[Activity("Orux")]
public sealed class ValidateSelection : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    ) => DecisionContracts.Selection(input);
}

/// <summary>Converts a judgement to a disposition without settling the review.</summary>
[Activity("Orux")]
public sealed class ValidateJudgement : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    )
    {
        RunStore store = context.GetRequiredService<RunStore>();
        BrainReceipt item = store.Activation(context.ExecutionRunId()).Item;
        return DecisionContracts.Judgement(input, store.HasObservation(item));
    }
}

/// <summary>Isolates a queued experiment from ordinary Discovery tools.</summary>
[Activity("Orux")]
public sealed class RouteExperiment : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    )
    {
        RunStore store = context.GetRequiredService<RunStore>();
        BrainReceipt item = store.Activation(context.ExecutionRunId()).Item;
        if (store.ExperimentReference(item) is not string reference)
            return ValueTask.FromResult((input, "ordinary"));
        string evidence = JsonSerializer.Serialize(
            new
            {
                stage = "prediction",
                source = "discovery",
                eventId = reference,
                obligation = store.ReviewDetails(reference),
            }
        );
        return ValueTask.FromResult((evidence, "review"));
    }
}
