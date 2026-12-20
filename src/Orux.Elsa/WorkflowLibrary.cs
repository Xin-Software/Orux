using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Elsa.Workflows;
using Elsa.Workflows.Management;
using Elsa.Workflows.Management.Filters;
using Elsa.Workflows.Management.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Orux.Core;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

/// <summary>Loads and manages versioned workflow definitions.</summary>
public sealed partial class WorkflowLibrary(
    IServiceScopeFactory scopes,
    IWorkflowDefinitions store,
    ISessionStore sessions,
    WorkflowDirectory location,
    Catalog catalog
) : BackgroundService
{
    private readonly SemaphoreSlim changes = new(1);
    private Dictionary<string, string> diagnostics = [];
    private HashSet<string> invalidIds = [];
    private readonly Dictionary<string, string> scanned = [];

    private volatile bool initialized;

    /// <summary>Loads workflow descriptors and initializes the definition library.</summary>
    public async Task Initialize()
    {
        using IServiceScope scope = scopes.CreateScope();
        await AuthoringExtensions.LoadDescriptors(scope.ServiceProvider, catalog);
        if (catalog.ShowExamples)
            foreach ((string name, string version) in catalog.Builtins)
            {
                string file = Path.Combine(AppContext.BaseDirectory, "Definitions", name + ".json");
                string text = File.ReadAllText(file);
                using var document = JsonDocument.Parse(text);
                if (!document.RootElement.TryGetProperty("rows", out _))
                    throw new InvalidDataException(
                    "Built-in workflows require an editable typed definition."
                );
                WorkflowDesign design = document.RootElement.Deserialize<WorkflowDesign>(
                    WorkflowDesign.Json
                )!.PinTypes(catalog);
                string[] errors = design.Check(catalog);
                if (design.Id != name || errors.Length > 0)
                    throw new InvalidDataException(
                    $"Invalid built-in {name}: {string.Join("; ", errors)}"
                );
                string body = design.Native(catalog);
                using var native = JsonDocument.Parse(body);
                catalog.BuiltinDefinitions.Add(
                    version,
                    new(
                    name,
                    body,
                    design,
                    Contract(native.RootElement, version)
                )
                );
                if (store.RevisionBody(version) is { } previous && previous != body)
                    throw new InvalidDataException(
                        $"Built-in revision {version} changed. "
                            + "Reset development state or restore its original definition."
                    );
                store.RecordDefinition(new(name, version, body, file), false);
                await new WorkflowImporter(scopes).Import(body, version);
            }
        EnsureDirectory(location);
        catalog.LoadRevision = LoadRevision;
        catalog.ReadContract = LoadContract;
        catalog.CallableRevisions = store.CallableRevisions;
        catalog.IsPublished = store.IsPublished;
        foreach (WorkflowFileReference file in store.Files())
            if (Path.GetDirectoryName(file.Path)
                != Path.TrimEndingDirectorySeparator(location.Directory))
                store.RemoveFile(file.Id);
            else if (catalog.Known(file.Version))
                catalog.Active[file.Id] = file.Version;
        await Refresh();
        // Refresh reconciles files already moved. Discard intents that never reached disk.
        if (store is IManagedPublications managed && diagnostics.Count == 0)
            managed.DiscardUnpublished();

        initialized = true;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        while (await timer.WaitForNextTickAsync(ct))
        {
            if (!initialized)
                continue;
            await changes.WaitAsync(ct);
            try
            {
                await Refresh();
            }
            catch (Exception e) when (DefinitionError(e))
            {
                diagnostics[location.Directory] = e.Message;
            }
            finally
            {
                changes.Release();
            }
        }
    }

    private bool MatchesDraft(string version, WorkflowDraft draft)
    {
        try
        {
            WorkflowDesign? model = draft.Design.Deserialize<WorkflowDesign>(WorkflowDesign.Json);
            return model != null && model.Check(catalog).Length == 0 && Hash(
                model.Native(catalog)
            ) == version;
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return false;
        }
    }

    private async Task Refresh()
    {
        var errors = new Dictionary<string, string>();
        Dictionary<string, List<DefinitionFile>> entries = Scan(
            location,
            errors,
            out string[] paths
        );
        catalog.PendingContracts = Candidates(entries, errors);
        try
        {
            List<WorkflowFileReference> files = store.Files();
            foreach ((string? id, List<DefinitionFile>? list) in entries)
            {
                if (list.Count > 1)
                {
                    foreach (DefinitionFile conflict in list)
                        errors[conflict.Path] =
                            $"Duplicate workflow {id}: {string.Join(
                                ", ",
                                list.Select(
                                f => Path.GetFileName(f.Path)
                            )
                            )}";
                    continue;
                }
                DefinitionFile file = list[0];
                if (
                    scanned.GetValueOrDefault(file.Path) == file.Version
                    && catalog.Active.GetValueOrDefault(id) == file.Version
                )
                    continue;
                if (!errors.ContainsKey(file.Path))
                    await Activate(file, files, errors);
            }
            foreach (WorkflowFileReference file in files)
                if (!entries.ContainsKey(file.Id) && !errors.ContainsKey(file.Path))
                {
                    catalog.Active.TryRemove(file.Id, out _);
                    scanned.Remove(file.Path);
                    store.RemoveFile(file.Id);
                }
        }
        finally { catalog.PendingContracts = new Dictionary<string, CallableWorkflow>(); }
        foreach (string obsolete in scanned.Keys.Except(paths).ToArray()) scanned.Remove(obsolete);
        invalidIds = entries.Where(
            pair => pair.Value.Any(
            f => errors.ContainsKey(f.Path)
        )
        ).Select(pair => pair.Key).ToHashSet();
        diagnostics = errors;
    }

    private Dictionary<string, CallableWorkflow> Candidates(
        Dictionary<string, List<DefinitionFile>> entries,
        Dictionary<string, string> errors
    )
    {
        var candidates = new Dictionary<string, CallableWorkflow>();
        foreach (List<DefinitionFile>? list in entries.Values.Where(
            l => l.Count == 1 && scanned.GetValueOrDefault(
            l[0].Path
        ) != l[0].Version
        ))
            try
            {
                using var document = JsonDocument.Parse(list[0].Body);
                if (Contract(document.RootElement, list[0].Version) is { } contract)
                    candidates[list[0].Version] = contract;
            }
            catch (Exception e) when (DefinitionError(e)) { errors[list[0].Path] = e.Message; }
        return candidates;
    }

    private async Task Activate(
        DefinitionFile file,
        List<WorkflowFileReference> files,
        Dictionary<string, string> errors
    )
    {
        string id = file.Id;
        try
        {
            using IDisposable? publication = BeginPublication(catalog);
            Catalog.LoadedWorkflow loaded = await Prepare(file.Body, file.Version);
            if (!files.Contains(
                new WorkflowFileReference(file.Id, file.Version, file.Path)
            ))
            {
                WorkflowFileReference? previous = files.SingleOrDefault(f => f.Id == id);
                WorkflowDraft? draft = store.Draft(id);
                if (draft != null && draft.Basis == previous?.Version && MatchesDraft(
                    file.Version,
                    draft
                ))
                    store.PublishDraft(file, draft);
                else
                    store.RecordDefinition(file, true);
            }
            Remember(file.Version, loaded, imported: true);
            catalog.Active[id] = file.Version;
            scanned[file.Path] = file.Version;
        }
        catch (Exception e) when (DefinitionError(e))
        {
            errors[file.Path] = e.Message;
        }
    }

}

internal sealed class WorkflowImporter(IServiceScopeFactory scopes)
{
    internal async Task Import(string body, string version)
    {
        using IServiceScope scope = scopes.CreateScope();
        IServiceProvider services = scope.ServiceProvider;
        if (
            await services
                .GetRequiredService<IWorkflowDefinitionStore>()
                .FindAsync(new WorkflowDefinitionFilter { Id = version }) != null
        )
            return;
        JsonObject native = JsonNode.Parse(body)!.AsObject();
        native["id"] = version;
        native["definitionId"] = version;
        native["version"] = 1;
        WorkflowDefinitionModel model = services
            .GetRequiredService<IActivitySerializer>()
            .Deserialize<WorkflowDefinitionModel>(native.ToJsonString());
        ImportWorkflowResult imported = await services
            .GetRequiredService<IWorkflowDefinitionImporter>()
            .ImportAsync(new SaveWorkflowDefinitionRequest { Model = model, Publish = true });
        if (!imported.Succeeded || imported.WorkflowDefinition.Id != version)
            throw new InvalidDataException("Elsa could not import definition.");
    }
}


/// <summary>Configures the workflow definition directory and cache.</summary>
/// <param name="Directory">The workflow definition directory path.</param>
/// <param name="CacheEntries">The maximum number of cached workflow definitions.</param>
public sealed record WorkflowDirectory(string Directory, int CacheEntries = 16);

internal static class WorkflowDefinitionFiles
{
    internal static IDisposable? BeginPublication(Catalog catalog) =>
        catalog.Access.Providers?.BeginPublication();

    internal static void EnsureDirectory(WorkflowDirectory location)
    {
        Directory.CreateDirectory(location.Directory);
        Skills.CheckPath(location.Directory);
    }

    internal static async Task<WorkflowDraft> WriteDefinition(
        DefinitionFile file,
        string? active,
        Func<Action, WorkflowDraft> commit
    )
    {
        string temp = file.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, file.Body);
            string? diskVersion = File.Exists(file.Path) ? Hash(
                Encoding.UTF8.GetString(
                    Skills.ReadFile(file.Path, WorkflowDesign.DefinitionBytes)
                )
            ) : null;
            if (diskVersion != active)
                throw new ApiError(409, "file_changed");
            return commit(() => File.Move(temp, file.Path, overwrite: active != null));
        }
        finally
        {
            File.Delete(temp);
        }
    }

    internal static string Hash(string body) =>
        "local-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)));

    internal static bool DefinitionError(Exception e) => e switch
    {
        JsonException or ApiError or InvalidDataException or KeyNotFoundException => true,
        InvalidOperationException or ArgumentException or IOException => true,
        UnauthorizedAccessException or NullReferenceException => true,
        _ => false,
    };

    internal static Dictionary<string, List<DefinitionFile>> Scan(
        WorkflowDirectory location,
        Dictionary<string, string> errors,
        out string[] paths
    )
    {
        EnsureDirectory(location);
        var entries = new Dictionary<string, List<DefinitionFile>>();
        paths = Directory.EnumerateFiles(location.Directory, "*.json")
            .Take(257).Order().ToArray();
        if (paths.Length > 256)
            throw new InvalidDataException("Too many workflow files.");
        foreach (string path in paths)
        {
            try
            {
                byte[] bytes = Skills.ReadFile(path, WorkflowDesign.DefinitionBytes);
                string body = new UTF8Encoding(false, true).GetString(bytes);
                using var doc = JsonDocument.Parse(body);
                string id =
                    Fields.Text(doc.RootElement, "definitionId", 64)
                    ?? throw new InvalidDataException("Missing definitionId.");
                if (!entries.TryGetValue(id, out List<DefinitionFile>? list))
                    entries[id] = list = [];
                list.Add(new(id, Hash(body), body, path));
            }
            catch (Exception e) when (DefinitionError(e))
            {
                errors[path] = e.Message;
            }
        }
        return entries;
    }
}
