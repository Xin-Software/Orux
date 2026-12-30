using Xin.Libs.Framework;
using Orux.Application.Workflows.Queries;
using Orux.Application.Workflows.Commands;
using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

/// <summary>Loads and manages versioned workflow definitions.</summary>
public sealed partial class WorkflowLibrary(
    IServiceScopeFactory scopes,
    IQueryBus queries,
    ICommandBus commands,
    WorkflowDirectory location,
    Catalog catalog,
    IManagedPublications managed) : BackgroundService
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
        AuthoringExtensions.LoadDescriptors(scope.ServiceProvider, catalog);
        if (catalog.ShowExamples)
            foreach ((string name, string version) in catalog.Builtins)
            {
                DefinitionFile file = Builtin(name, version, catalog);
                string body = file.Body;
                WorkflowDesign design = WorkflowRevision.Read(body).Design;
                string native = design.Native(catalog);
                catalog.BuiltinDefinitions.Add(
                    version,
                    new(name, native, design, Contract(design, version)));
                if (queries.Get<RevisionBodyQuery, string?>(
                        new(version)).Require() is { } previous && previous != body)
                    throw new InvalidDataException(
                        $"Built-in revision {version} changed. "
                            + "Reset development state or restore its original definition.");
                commands.Send<RecordDefinitionCommand, int>(new(file, false)).Require();
            }
        EnsureDirectory(location);
        catalog.LoadRevision = LoadRevision;
        catalog.ReadContract = LoadContract;
        catalog.CallableRevisions = () => queries.Get<CallableRevisionsQuery, List<string>>(
                new()).Require();
        catalog.IsPublished = (id, version) => queries.Get<IsPublishedQuery, bool>(
                new(id, version)).Require();
        foreach (WorkflowFileReference file in queries.Get<FilesQuery, List<WorkflowFileReference>>(
                new()).Require())
            if (Path.GetDirectoryName(file.Path)
                != Path.TrimEndingDirectorySeparator(location.Directory))
                commands.Send<RemoveFileCommand, int>(new(file.Id)).Require();
            else if (catalog.Known(file.Version))
                catalog.Active[file.Id] = file.Version;
        await Refresh();
        // Refresh reconciles files already moved. Discard intents that never reached disk.
        if (diagnostics.Count == 0)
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
            return model != null && PrepareDraft(model).Version == version;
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
            out string[] paths);
        catalog.PendingContracts = Candidates(entries, errors);
        try
        {
            List<WorkflowFileReference> files =
                queries.Get<FilesQuery, List<WorkflowFileReference>>(
                    new()).Require();
            foreach ((string? id, List<DefinitionFile>? list) in entries)
            {
                if (list.Count > 1)
                {
                    foreach (DefinitionFile conflict in list)
                        errors[conflict.Path] =
                            $"Duplicate workflow {id}: {string.Join(
                                ", ",
                                list.Select(
                                f => Path.GetFileName(f.Path)))}";
                    continue;
                }
                DefinitionFile file = list[0];
                if (
                    scanned.GetValueOrDefault(file.Path) == file.Version
                    && catalog.Active.GetValueOrDefault(id) == file.Version
                )
                    continue;
                if (!errors.ContainsKey(file.Path))
                    Activate(file, files, errors);
            }
            foreach (WorkflowFileReference file in files)
                if (!entries.ContainsKey(file.Id) && !errors.ContainsKey(file.Path))
                {
                    catalog.Active.TryRemove(file.Id, out _);
                    scanned.Remove(file.Path);
                    commands.Send<RemoveFileCommand, int>(new(file.Id)).Require();
                }
        }
        finally
        {
            catalog.PendingContracts = new Dictionary<string, CallableWorkflow>();
        }
        foreach (string obsolete in scanned.Keys.Except(paths).ToArray())
            scanned.Remove(obsolete);
        invalidIds = entries.Where(
            pair => pair.Value.Any(
            f => errors.ContainsKey(f.Path))).Select(pair => pair.Key).ToHashSet();
        diagnostics = errors;
    }

    private Dictionary<string, CallableWorkflow> Candidates(
        Dictionary<string, List<DefinitionFile>> entries,
        Dictionary<string, string> errors)
    {
        var candidates = new Dictionary<string, CallableWorkflow>();
        foreach (List<DefinitionFile>? list in entries.Values.Where(
            l => l.Count == 1 && scanned.GetValueOrDefault(
            l[0].Path) != l[0].Version))
            try
            {
                WorkflowDesign design = WorkflowRevision.Read(list[0].Body).Design;
                if (Contract(design, list[0].Version) is { } contract)
                    candidates[list[0].Version] = contract;
            }
            catch (Exception e) when (DefinitionError(e))
            {
                errors[list[0].Path] = e.Message;
            }
        return candidates;
    }

    private void Activate(
        DefinitionFile file,
        List<WorkflowFileReference> files,
        Dictionary<string, string> errors)
    {
        string id = file.Id;
        try
        {
            using IDisposable? publication = BeginPublication(catalog);
            Catalog.LoadedWorkflow loaded = Parse(file.Body, file.Version);
            if (!files.Contains(
                new WorkflowFileReference(file.Id, file.Version, file.Path)))
            {
                WorkflowFileReference? previous = files.SingleOrDefault(f => f.Id == id);
                WorkflowDraft? draft = queries.Get<DraftQuery, WorkflowDraft?>(new(id)).Require();
                if (draft != null && draft.Basis == previous?.Version && MatchesDraft(
                    file.Version,
                    draft))
                    commands.Send<PublishDraftCommand, WorkflowDraft>(new(file, draft)).Require();
                else
                    commands.Send<RecordDefinitionCommand, int>(new(file, true)).Require();
            }
            Remember(file.Version, loaded);
            catalog.Active[id] = file.Version;
            scanned[file.Path] = file.Version;
        }
        catch (Exception e) when (DefinitionError(e))
        {
            errors[file.Path] = e.Message;
        }
    }

}

/// <summary>Configures the workflow definition directory and cache.</summary>
/// <param name="Directory">The workflow definition directory path.</param>
/// <param name="CacheEntries">The maximum number of cached workflow definitions.</param>
public sealed record WorkflowDirectory(string Directory, int CacheEntries = 16);

internal static class WorkflowDefinitionFiles
{
    internal static DefinitionFile Builtin(string name, string version, Catalog catalog)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Definitions", name + ".json");
        WorkflowDesign draft = JsonSerializer.Deserialize<WorkflowDesign>(
            File.ReadAllText(path),
            WorkflowDesign.Json) ?? throw new InvalidDataException($"Missing built-in {name}.");
        string[] errors = draft.Check(catalog);
        if (draft.Id != name || errors.Length > 0)
            throw new InvalidDataException($"Invalid built-in {name}: {string.Join("; ", errors)}");
        return new(name, version, WorkflowRevision.Create(draft, catalog), path);
    }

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
        Func<Action, WorkflowDraft> commit)
    {
        string temp = file.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, file.Body);
            string? diskVersion = File.Exists(file.Path) ? Hash(
                Encoding.UTF8.GetString(
                    Skills.ReadFile(file.Path, WorkflowDesign.DefinitionBytes))) : null;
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
        out string[] paths)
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
                    Fields.Text(doc.RootElement.GetProperty("design"), "id", 64)
                    ?? throw new InvalidDataException("Missing workflow ID.");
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
