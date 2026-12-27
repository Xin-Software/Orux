using System.Text.Json;

namespace Orux.Workflows;

/// <summary>Registers the built-in workflow activities.</summary>
public static class WorkflowActivities
{
    /// <summary>Registers the activity descriptors and expression support in the module.</summary>
    public static void AddWorkflowActivities(
        this ActivityRegistry module,
        bool eventIngress = false)
    {
        module.AddIsolatedActivity<WorkflowInputBlock>(
            new(
                "Workflow Input",
                [],
                ["done"],
                [],
                ["result"]));
        module.AddIsolatedActivity<ReturnBlock>(new("Return", [], ["done"], ["value"], ["result"]));
        module.AddIsolatedActivity<CallWorkflow>(
            new(
                "Call workflow",
                ["text", "tools"],
                ["done"],
                ["input"],
                ["result"]));
        module.AddIsolatedActivity<DelegateWorkflow>(
            new(
                "Delegate workflow",
                ["text", "tools"],
                ["done"],
                ["input"],
                ["result"],
                OutputSchema: System.Text.Json.JsonSerializer.SerializeToElement(
                    new { type = "string" })));
        module.AddWorkflowActivity<TextInput>(
            new(
                "Text input",
                ["text"],
                ["done"],
                [],
                ["answer"],
                true));
        module.AddWorkflowActivity<ChoiceInput>(
            new(
                "Choice",
                ["text"],
                ["Option A", "Option B"],
                [],
                ["answer"],
                true,
                true));
        module.AddWorkflowActivity<ConfirmationInput>(
            new(
                "Confirmation",
                ["text"],
                ["approve", "reject"],
                [],
                ["answer"],
                true));
        module.AddIsolatedActivity<ConditionBlock>(
            new(
                "Condition",
                ["text", "op", "operand"],
                ["true", "false"],
                ["value"],
                ["result"]));
        module.AddIsolatedActivity<SetVariableBlock>(
            new(
                "Set variable",
                ["text", "op", "variable", "variableScope"],
                ["done"],
                [],
                ["result"]));
        module.AddIsolatedActivity<ConstructObjectBlock>(
            new(
                "Construct Object",
                [],
                ["done"],
                ["properties"],
                ["result"]));
        module.AddIsolatedActivity<ConstructArrayBlock>(
            new(
                "Construct Array",
                [],
                ["done"],
                ["items"],
                ["result"]));
        module.AddIsolatedActivity<FormatTextBlock>(
            new(
                "Format text",
                [],
                ["done"],
                ["values"],
                ["result"]));
        module.AddIsolatedActivity<ConvertValueBlock>(
            new(
                "Convert",
                [],
                ["done"],
                ["value"],
                ["result"]));
        module.AddIsolatedActivity<FallbackBlock>(
            new(
                "Fallback",
                [],
                ["done"],
                ["value"],
                ["result"]));
        module.AddIsolatedActivity<LoopBlock>(
            new(
                "Loop",
                ["tools"],
                [],
                ["initial state"],
                ["result"],
                DynamicExits: true));
        module.AddIsolatedActivity<CancelBlock>(new("Cancel", [], ["done"], [], ["result"]));
        module.AddIsolatedActivity<RaceBlock>(
            new(
                "Race",
                [],
                [],
                [],
                ["winner"],
                DynamicExits: true));
        module.AddIsolatedActivity<SettlementBlock>(
            new(
                "Wait for settlement",
                [],
                ["done"],
                [],
                ["result"]));
        module.AddIsolatedActivity<MergeBlock>(new("Merge", [], ["done"], [], []));
        module.AddIsolatedActivity<JoinBlock>(new("Join", [], ["done"], [], []));
        module.AddIsolatedActivity<ParallelBlock>(
            new(
                "Parallel",
                [],
                ["Branch A", "Branch B"],
                [],
                [],
                false,
                true));
        module.AddAuthorableActivity<ReadSkill>();
        if (eventIngress)
            module.AddWorkflowActivity<WaitForEvent>(
                new(
                    "Wait for event",
                    [],
                    ["done"],
                    [],
                    ["result"],
                    InputSchema: JsonSerializer.SerializeToElement(new { type = "null" }),
                    OutputSchema: JsonSerializer.SerializeToElement(new { type = "string" })));
    }
}

/// <summary>Prompts for a text response.</summary>
public sealed class TextInput : WorkflowBlock;

/// <summary>Prompts for a selection from configured choices.</summary>
public sealed class ChoiceInput : WorkflowBlock;

/// <summary>Prompts for an approval or rejection.</summary>
public sealed class ConfirmationInput : WorkflowBlock;

/// <summary>Routes execution according to a condition.</summary>
public sealed class ConditionBlock : WorkflowBlock;

/// <summary>Sets a workflow variable.</summary>
public sealed class SetVariableBlock : WorkflowBlock;


/// <summary>Starts parallel workflow branches.</summary>
public sealed class ParallelBlock : WorkflowBlock;

/// <summary>Produces the workflow input as an activity result.</summary>
public sealed class WorkflowInputBlock : WorkflowBlock;

/// <summary>Returns a value from the workflow.</summary>
public sealed class ReturnBlock : WorkflowBlock;


// Scheduling is performed by the pinned graph before these activities execute.
/// <summary>Merges branch results.</summary>
public sealed class MergeBlock : WorkflowBlock;

/// <summary>Waits for branches to join.</summary>
public sealed class JoinBlock : WorkflowBlock;

/// <summary>Constructs an object from supplied properties.</summary>
public sealed class ConstructObjectBlock : WorkflowBlock;
/// <summary>Constructs an array from supplied items.</summary>
public sealed class ConstructArrayBlock : WorkflowBlock;
/// <summary>Formats text from supplied values.</summary>
public sealed class FormatTextBlock : WorkflowBlock;
/// <summary>Converts an input value.</summary>
public sealed class ConvertValueBlock : WorkflowBlock;
/// <summary>Provides a fallback value.</summary>
public sealed class FallbackBlock : WorkflowBlock;

/// <summary>Requests cancellation in the workflow.</summary>
public sealed class CancelBlock : WorkflowBlock;
/// <summary>Selects the first branch to win a race.</summary>
public sealed class RaceBlock : WorkflowBlock;
/// <summary>Waits for cancellation settlement.</summary>
public sealed class SettlementBlock : WorkflowBlock;
