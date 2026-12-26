using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainPolicy(
    Catalog Catalog)
{
    internal bool CoordinatorAllowed(
        WorkflowDesign design,
        HashSet<string> visited,
        bool integration = false)
    {
        if (integration && (design.Callable is not { Grants.Length: 0 }
            || design.Data?.Variables.Any(v => v.Scope == "session") == true))
            return false;
        return design.Rows.All(
            row => Isolated(row) && (!integration || IntegrationAllowed(row))
                && Bindings(row).All(key => PermittedCall(row, key, visited, integration)));
    }

    private static readonly HashSet<string> IntegrationMethods =
        [
            "settle", "catalogue",
            "recall", "history", "subjectInput", "orientSubject",
            "replace", "learn", "checkpoint",
        ];

    private static bool IntegrationAllowed(WorkflowRow row)
    {
        if (row.Kind == "Delegate workflow")
            return false;
        if (row.Kind != "Agent records")
            return true;
        // The supplied graph includes a dormant replacement branch. Integration history
        // never requests reflection. RecordOperations rejects a direct replacement.
        if (row.Configuration?.TryGetValue("method", out JsonElement method) != true)
            return false;
        return method.GetString() is { } name && IntegrationMethods.Contains(name);
    }

    internal static IEnumerable<string> Bindings(WorkflowRow row) =>
        row.ContextWorkflow is { } manager
            ? (row.Tools ?? []).Append(manager.Binding) : row.Tools ?? [];

    // Shared coordination cannot wait for human input or carry a previous sender's history.
    private bool Isolated(WorkflowRow row) =>
        row is { History: false, ToolContract: null, FileSource: null }
            && Catalog.Activities[row.Kind] is { SupportsIsolation: true, GrantType: null };

    private bool PermittedCall(
        WorkflowRow row,
        string key,
        HashSet<string> visited,
        bool integration)
    {
        if (!Catalog.TryCallable(key, out CallableWorkflow? target) || !Catalog.Available(target))
            return false;
        if (row.ChildSessions?.GetValueOrDefault(key)?.Delegate == true
            || row.Kind == "Delegate workflow")
            return !integration;
        if (row.ChildSessions?.ContainsKey(key) == true)
            return false;
        return !visited.Add(target.Version)
            || (Catalog.DesignFor(target.Version) is { } child
                && CoordinatorAllowed(child, visited, integration));
    }
}
