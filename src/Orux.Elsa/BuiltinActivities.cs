using Elsa.Expressions.Contracts;
using Elsa.Features.Services;
using Elsa.Workflows.Attributes;
using Elsa.Extensions;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

/// <summary>Registers the built-in workflow activities.</summary>
public static class WorkflowActivities
{
    /// <summary>Registers the activity descriptors and expression support in the module.</summary>
    public static void AddWorkflowActivities(this IModule module)
    {
        module.AddWorkflowActivity<WorkflowInputBlock>(
            new(
                "Workflow Input",
                [],
                ["done"],
                [],
                ["result"]
            )
        );
        module.AddWorkflowActivity<ReturnBlock>(new("Return", [], ["done"], ["value"], ["result"]));
        module.AddWorkflowActivity<CallWorkflow>(
            new(
                "Call workflow",
                ["text", "tools"],
                ["done"],
                ["input"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<DelegateWorkflow>(
            new(
                "Delegate workflow",
                ["text", "tools"],
                ["done"],
                ["input"],
                ["result"],
                OutputSchema: System.Text.Json.JsonSerializer.SerializeToElement(
                    new { type = "string" }
                )
            )
        );
        module.AddWorkflowActivity<TextInput>(
            new(
                "Text input",
                ["text"],
                ["done"],
                [],
                ["answer"],
                true
            )
        );
        module.AddWorkflowActivity<ChoiceInput>(
            new(
                "Choice",
                ["text"],
                ["Option A", "Option B"],
                [],
                ["answer"],
                true,
                true
            )
        );
        module.AddWorkflowActivity<ConfirmationInput>(
            new(
                "Confirmation",
                ["text"],
                ["approve", "reject"],
                [],
                ["answer"],
                true
            )
        );
        module.AddWorkflowActivity<ConditionBlock>(
            new(
                "Condition",
                ["text", "op", "operand"],
                ["true", "false"],
                ["value"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<SetVariableBlock>(
            new(
                "Set variable",
                ["text", "op", "variable", "variableScope"],
                ["done"],
                [],
                ["result"]
            )
        );
        module.AddWorkflowActivity<ConstructObjectBlock>(
            new(
                "Construct Object",
                [],
                ["done"],
                ["properties"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<ConstructArrayBlock>(
            new(
                "Construct Array",
                [],
                ["done"],
                ["items"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<FormatTextBlock>(
            new(
                "Format text",
                [],
                ["done"],
                ["values"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<ConvertValueBlock>(
            new(
                "Convert",
                [],
                ["done"],
                ["value"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<FallbackBlock>(
            new(
                "Fallback",
                [],
                ["done"],
                ["value"],
                ["result"]
            )
        );
        module.AddWorkflowActivity<LoopBlock>(
            new(
                "Loop",
                ["tools"],
                [],
                ["initial state"],
                ["result"],
                DynamicExits: true
            )
        );
        module.AddActivity<LoopIterationBlock>();
        module.AddActivity<Elsa.Workflows.Activities.While>();
        module.Services.AddSingleton<IExpressionDescriptorProvider, LoopCondition>();
        module.AddWorkflowActivity<CancelBlock>(new("Cancel", [], ["done"], [], ["result"]));
        module.AddWorkflowActivity<RaceBlock>(
            new(
                "Race",
                [],
                [],
                [],
                ["winner"],
                DynamicExits: true
            )
        );
        module.AddWorkflowActivity<SettlementBlock>(
            new(
                "Wait for settlement",
                [],
                ["done"],
                [],
                ["result"]
            )
        );
        module.AddWorkflowActivity<MergeBlock>(new("Merge", [], ["done"], [], []));
        module.AddWorkflowActivity<JoinBlock>(new("Join", [], ["done"], [], []));
        module.AddWorkflowActivity<ParallelBlock>(
            new(
                "Parallel",
                [],
                ["Branch A", "Branch B"],
                [],
                [],
                false,
                true
            )
        );
    }
}

/// <summary>Prompts for a text response.</summary>
[Activity("Orux")]
public sealed class TextInput : WorkflowBlock;

/// <summary>Prompts for a selection from configured choices.</summary>
[Activity("Orux")]
public sealed class ChoiceInput : WorkflowBlock;

/// <summary>Prompts for an approval or rejection.</summary>
[Activity("Orux")]
public sealed class ConfirmationInput : WorkflowBlock;

/// <summary>Routes execution according to a condition.</summary>
[Activity("Orux")]
public sealed class ConditionBlock : WorkflowBlock;

/// <summary>Sets a workflow variable.</summary>
[Activity("Orux")]
public sealed class SetVariableBlock : WorkflowBlock;


/// <summary>Starts parallel workflow branches.</summary>
[Activity("Orux")]
public sealed class ParallelBlock : WorkflowBlock;

/// <summary>Produces the workflow input as an activity result.</summary>
[Activity("Orux")]
public sealed class WorkflowInputBlock : WorkflowBlock;

/// <summary>Returns a value from the workflow.</summary>
[Activity("Orux")]
public sealed class ReturnBlock : WorkflowBlock;


// Scheduling is performed by Elsa's pinned merge metadata before these activities execute.
/// <summary>Merges branch results.</summary>
[Activity("Orux")]
public sealed class MergeBlock : WorkflowBlock;

/// <summary>Waits for branches to join.</summary>
[Activity("Orux")]
public sealed class JoinBlock : WorkflowBlock;

/// <summary>Constructs an object from supplied properties.</summary>
[Activity("Orux")]
public sealed class ConstructObjectBlock : WorkflowBlock;
/// <summary>Constructs an array from supplied items.</summary>
[Activity("Orux")]
public sealed class ConstructArrayBlock : WorkflowBlock;
/// <summary>Formats text from supplied values.</summary>
[Activity("Orux")]
public sealed class FormatTextBlock : WorkflowBlock;
/// <summary>Converts an input value.</summary>
[Activity("Orux")]
public sealed class ConvertValueBlock : WorkflowBlock;
/// <summary>Provides a fallback value.</summary>
[Activity("Orux")]
public sealed class FallbackBlock : WorkflowBlock;

/// <summary>Requests cancellation in the workflow.</summary>
[Activity("Orux")]
public sealed class CancelBlock : WorkflowBlock;
/// <summary>Selects the first branch to win a race.</summary>
[Activity("Orux")]
public sealed class RaceBlock : WorkflowBlock;
/// <summary>Waits for cancellation settlement.</summary>
[Activity("Orux")]
public sealed class SettlementBlock : WorkflowBlock;
