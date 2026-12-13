using Orux.Core;
using Elsa.Features.Services;
using Elsa.Workflows.Attributes;
using System.Globalization;
using Elsa.Extensions;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

public static class WorkflowActivities
{
    public static void AddWorkflowActivities(this IModule module)
    {
        module.AddWorkflowActivity<WorkflowInputBlock>(new("Workflow Input", [], ["done"], [], ["result"]));
        module.AddWorkflowActivity<ReturnBlock>(new("Return", [], ["done"], ["value"], ["result"]));
        module.AddWorkflowActivity<CallWorkflow>(new("Call workflow", ["text", "tools"], ["done"], ["input"], ["result"]));
        module.AddWorkflowActivity<TextInput>(new("Text input", ["text"], ["done"], [], ["answer"], true));
        module.AddWorkflowActivity<ChoiceInput>(new("Choice", ["text"], ["Option A", "Option B"], [], ["answer"], true, true));
        module.AddWorkflowActivity<ConfirmationInput>(new("Confirmation", ["text"], ["approve", "reject"], [], ["answer"], true));
        module.AddWorkflowActivity<ConditionBlock>(new("Condition", ["text", "op", "operand"], ["true", "false"], ["value"], ["result"]));
        module.AddWorkflowActivity<SetVariableBlock>(new("Set variable", ["text", "op", "variable", "variableScope"], ["done"], [], ["result"]));
        module.AddWorkflowActivity<ConstructObjectBlock>(new("Construct Object", [], ["done"], ["properties"], ["result"]));
        module.AddWorkflowActivity<ConstructArrayBlock>(new("Construct Array", [], ["done"], ["items"], ["result"]));
        module.AddWorkflowActivity<FormatTextBlock>(new("Format text", [], ["done"], ["values"], ["result"]));
        module.AddWorkflowActivity<ConvertValueBlock>(new("Convert", [], ["done"], ["value"], ["result"]));
        module.AddWorkflowActivity<FallbackBlock>(new("Fallback", [], ["done"], ["value"], ["result"]));
        module.AddWorkflowActivity<LoopBlock>(new("Loop", ["tools"], [], ["initial state"], ["result"], DynamicExits: true));
        module.AddActivity<LoopIterationBlock>();
        module.AddActivity<Elsa.Workflows.Activities.While>();
        module.Services.AddSingleton<Elsa.Expressions.Contracts.IExpressionDescriptorProvider, LoopCondition>();
        module.AddWorkflowActivity<CancelBlock>(new("Cancel", [], ["done"], [], ["result"]));
        module.AddWorkflowActivity<RaceBlock>(new("Race", [], [], [], ["winner"], DynamicExits: true));
        module.AddWorkflowActivity<SettlementBlock>(new("Wait for settlement", [], ["done"], [], ["result"]));
        module.AddWorkflowActivity<MergeBlock>(new("Merge", [], ["done"], [], []));
        module.AddWorkflowActivity<JoinBlock>(new("Join", [], ["done"], [], []));
        module.AddWorkflowActivity<ParallelBlock>(new("Parallel", [], ["Branch A", "Branch B"], [], [], false, true));
    }
}

[Activity("Orux")]
public sealed class TextInput : WorkflowBlock;

[Activity("Orux")]
public sealed class ChoiceInput : WorkflowBlock;

[Activity("Orux")]
public sealed class ConfirmationInput : WorkflowBlock;

[Activity("Orux")]
public sealed class ConditionBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class SetVariableBlock : WorkflowBlock;


[Activity("Orux")]
public sealed class ParallelBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class WorkflowInputBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class ReturnBlock : WorkflowBlock;


// Scheduling is performed by Elsa's pinned merge metadata before these activities execute.
[Activity("Orux")]
public sealed class MergeBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class JoinBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class ConstructObjectBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class ConstructArrayBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class FormatTextBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class ConvertValueBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class FallbackBlock : WorkflowBlock;

[Activity("Orux")]
public sealed class CancelBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class RaceBlock : WorkflowBlock;
[Activity("Orux")]
public sealed class SettlementBlock : WorkflowBlock;
