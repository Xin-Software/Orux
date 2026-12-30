using Xin.Libs.Framework;
using Orux.Application;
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
    private readonly WorkflowRevisions revisions = new(catalog, queries, commands, location);
    private readonly SemaphoreSlim changes = new(1);
    private volatile bool initialized;

    /// <summary>Loads workflow descriptors and initializes the definition library.</summary>
    public Task Initialize()
    {
        using IServiceScope scope = scopes.CreateScope();
        AuthoringExtensions.LoadDescriptors(scope.ServiceProvider, catalog);
        revisions.Initialize();
        revisions.Refresh();
        // Refresh reconciles files already moved. Discard intents that never reached disk.
        if (revisions.Diagnostics.Count == 0)
            managed.DiscardUnpublished();

        initialized = true;
        return Task.CompletedTask;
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
                revisions.Refresh();
            }
            catch (Exception e) when (DefinitionError(e))
            {
                revisions.Diagnostics[location.Directory] = e.Message;
            }
            finally
            {
                changes.Release();
            }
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
