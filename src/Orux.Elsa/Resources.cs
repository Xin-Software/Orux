using Orux.Core;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;

namespace Orux.Workflows;

/// <summary>Reads a registered skill and records its use by the workflow.</summary>
[Activity("Orux")]
[Elsa.Workflows.Activities.Flowchart.Attributes.FlowNode("Done")]
public sealed class ReadSkill : ModuleActivity<string, string>
{
    /// <inheritdoc />
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string id
    )
    {
        (Resource? resource, string? content) = context.GetRequiredService<Skills>().Read(id);
        context.GetRequiredService<IResourceUse>().RecordResource(
            context.ExecutionRunId(),
            resource
        );
        return ValueTask.FromResult((content, "Done"));
    }
}
