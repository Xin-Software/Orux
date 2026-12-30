namespace Orux.Application.Workflows;

/// <summary>Carries managed publication data.</summary>
public sealed record ManagedPublication(
    string Author,
    string Rationale,
    string Evidence,
    string? BrainRun,
    bool Create = false)
{
    /// <summary>Checks whether evaluation has side effects.</summary>
    public static bool Pure(WorkflowDesign? graph) =>
        graph is { Callable.Grants.Length: 0 }
        && graph.Data?.Variables.Any(variable => variable.Scope != "run") != true
        && graph.Rows.All(Transformation);

    private static readonly HashSet<string> Transformations =
    [
        "Workflow Input", "Return", "Format text", "Convert", "Construct Array",
        "Construct Object", "Fallback", "Condition",
    ];

    private static bool Transformation(WorkflowRow row) =>
        row is { ContextWorkflow: null, ToolContract: null, FileSource: null }
        && row.Tools is null or []
        && Transformations.Contains(row.Kind);
}

/// <summary>Defines the contract for managed publications.</summary>
public interface IManagedPublications
{
    /// <summary>Discards unpublished changes.</summary>
    void DiscardUnpublished();

    /// <summary>Publishes the workflow draft.</summary>
    WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace);
}
