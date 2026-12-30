using System.Text.Json;

namespace Orux.Application.Administration;

/// <summary>Reports a protected provider and its command-line exit code.</summary>
public sealed class ProviderConflict(int exitCode, string message) : Exception(message)
{
    /// <summary>Reads remove provider.</summary>
    public int ExitCode => exitCode;
}

/// <summary>Persists the validated configuration edit under the publication lock.</summary>
public delegate void SaveProviderRemoval();

/// <summary>Stages one file replacement until the command pipeline accepts the edit.</summary>
public sealed class ProviderRemovalEdit(SaveProviderRemoval save)
{
    private bool pending;

    internal void Stage() => pending = true;

    /// <summary>Replaces the file under the publication and admission locks.</summary>
    public void Apply()
    {
        if (!pending)
            return;
        pending = false;
        save();
    }
}

/// <summary>Removes an unused provider after checking pinned and dynamic references.</summary>
public sealed record RemoveProvider(string Name, bool AllowDynamic) : ICommand<bool>;

internal sealed class RemoveProviderHandler(IAdministrationReader store, ProviderRemovalEdit edit)
    : ISyncCommandHandler<RemoveProvider, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(RemoveProvider command, CancellationToken cancellation)
    {
        if (store.ProtectsProvider(command.Name))
            throw new ProviderConflict(3, "An unfinished run protects this provider.");
        CheckPublished(command.Name, command.AllowDynamic);
        cancellation.ThrowIfCancellationRequested();
        edit.Stage();
        return Result<bool>.Success(true);
    }

    private void CheckPublished(string name, bool confirmed)
    {
        bool dynamicSelection = false;
        foreach (string body in store.PublishedBodies())
        {
            using var document = JsonDocument.Parse(body);
            WorkflowDesign design = document.RootElement.GetProperty("design")
                .Deserialize<WorkflowDesign>(WorkflowDesign.Json)!;
            foreach (WorkflowRow row in design.Rows)
            {
                ValueBinding? binding = row.InferenceSettings?.GetValueOrDefault("provider");
                if (binding is { Kind: not "literal" })
                {
                    dynamicSelection = true;
                    continue;
                }
                string? provider = binding?.Value.GetString() ?? row.Provider;
                if (provider == name)
                    throw new ProviderConflict(2, "A published workflow uses this provider.");
                dynamicSelection |= provider?.Contains("{{", StringComparison.Ordinal) == true;
            }
        }
        if (dynamicSelection && !confirmed)
            throw new ProviderConflict(
                4,
                "A published workflow selects its provider dynamically. "
                    + "It may fail after removal. Add --allow-dynamic to confirm.");
    }
}
