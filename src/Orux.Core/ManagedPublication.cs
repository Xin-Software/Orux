namespace Orux.Core;

internal sealed record ManagedPublication(
    string Author,
    string Rationale,
    string Evidence,
    string? BrainRun,
    bool Create = false
)
{
    internal static bool Pure(WorkflowDesign? graph) =>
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

internal interface IManagedPublications
{
    void DiscardUnpublished();

    WorkflowDraft Publish(
        DefinitionFile file,
        WorkflowDraft draft,
        ManagedPublication publication,
        Action replace
    );
}
