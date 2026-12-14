using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Qualification;

/// <summary>Identifies a resource used by a persistence fixture.</summary>
/// <param name="Type">The resource type.</param>
/// <param name="Id">The resource identifier.</param>
/// <param name="SchemaVersion">The resource schema version.</param>
/// <param name="Revision">The resource revision.</param>
public sealed record ResourceReference(string Type, string Id, int SchemaVersion, string Revision);

/// <summary>Selects a fixture resource by alias.</summary>
[Activity("Qualification")]
public sealed class SelectResource : CodeActivity<ResourceReference>
{
    /// <inheritdoc />
    protected override void Execute(ActivityExecutionContext context)
    {
        string? alias = context.GetWorkflowInput<string>("alias");
        ResourceReference selected = alias switch
        {
            "review" => new ResourceReference("prompt", "review-instructions", 1, "rev-7"),
            "draft" => new ResourceReference("prompt", "draft-instructions", 1, "rev-3"),
            _ => throw new InvalidOperationException($"Unknown qualification alias {alias}")
        };
        context.SetResult(selected);
    }
}

/// <summary>Copies a selected resource to the workflow output.</summary>
[Activity("Qualification")]
public sealed class ReadResource : CodeActivity
{
    /// <summary>Gets or sets the selected resource input.</summary>
    [Input]
    public Input<ResourceReference> Reference { get; set; } = default!;

    /// <inheritdoc />
    protected override void Execute(ActivityExecutionContext context)
    {
        ResourceReference reference = Reference.Get(context)
            ?? throw new InvalidOperationException("Missing selected resource");
        context.WorkflowExecutionContext.Output["resource"] = reference;
    }
}
