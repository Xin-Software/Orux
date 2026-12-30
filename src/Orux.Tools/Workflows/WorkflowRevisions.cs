using System.Text;
using System.Text.Json;
using Xin.Libs.Framework;
using Orux.Application.Workflows.Commands;
using Orux.Application.Workflows.Queries;
using Orux.Application;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

internal sealed class WorkflowRevisions(
    Catalog catalog,
    IQueryBus queries,
    ICommandBus commands,
    WorkflowDirectory location)
{
    private readonly Dictionary<string, Catalog.LoadedWorkflow> cached = new(
        StringComparer.Ordinal);
    private readonly Queue<string> order = new();

    private readonly Dictionary<string, string> scanned = [];
    internal Dictionary<string, string> Diagnostics { get; private set; } = [];
    internal HashSet<string> InvalidIds { get; private set; } = [];

    internal void Initialize()
    {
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
    }

    private CallableWorkflow? LoadContract(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out Catalog.LoadedWorkflow? hit))
                return hit.Contract;
        if (queries.Get<RevisionBodyQuery, string?>(
                new(version)).Require() is not { } body || Hash(body) != version)
            return null;
        try
        {
            return Contract(WorkflowRevision.Read(body).Design, version);
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return null;
        }
    }

    internal CallableWorkflow? Contract(WorkflowDesign definition, string version)
    {
        if (definition.Callable is not { } contract)
            return null;
        string id = definition.Id;
        var item = new CallableWorkflow(
            id,
            id,
            version,
            contract.Description,
            contract.Input,
            contract.Grants,
            contract.Outcomes);
        catalog.ValidateCallable(item);
        return item;
    }

    private Catalog.LoadedWorkflow? LoadRevision(string version)
    {
        lock (cached)
            if (cached.TryGetValue(version, out Catalog.LoadedWorkflow? hit))
                return hit;
        // Admission may own the ledger writer. Give up the cache lock before acquiring it.
        string? body = queries.Get<RevisionBodyQuery, string?>(new(version)).Require();
        if (body == null)
            return null;
        try
        {
            return Remember(version, Parse(body, version));
        }
        catch (Exception e) when (DefinitionError(e))
        {
            return null;
        }
    }

    internal Catalog.LoadedWorkflow Remember(
        string version,
        Catalog.LoadedWorkflow value)
    {
        lock (cached)
        {
            if (cached.TryAdd(version, value))
            {
                order.Enqueue(version);
                if (order.Count > location.CacheEntries)
                    cached.Remove(order.Dequeue());
            }
            return cached[version];
        }
    }

    internal Catalog.LoadedWorkflow Parse(string body, string version)
    {
        if (version != Hash(body))
            throw new InvalidDataException("Workflow version fingerprint mismatch.");
        WorkflowRevision revision = WorkflowRevision.Read(body);
        WorkflowDesign graph = revision.Design;
        string[] errors = graph.Check(catalog);
        if (errors.Length > 0)
            throw new InvalidDataException(string.Join("\n", errors));
        return new(graph.Id, revision.Compile(catalog), graph, Contract(graph, version));
    }

    internal DefinitionFile PrepareDraft(WorkflowDesign model)
    {
        string[] errors = model.Check(catalog);
        if (errors.Length != 0)
            throw new ApiError(422, string.Join("\n", errors));
        string body = WorkflowRevision.Create(model, catalog);
        if (Encoding.UTF8.GetByteCount(body) > WorkflowDesign.DefinitionBytes)
            throw new ApiError(422, "definition_too_large");
        string path = queries.Get<FilesQuery, List<WorkflowFileReference>>(
                new()).Require().SingleOrDefault(f => f.Id == model.Id)?.Path
            ?? Path.Combine(location.Directory, model.Id + ".json");
        return new(model.Id, Hash(body), body, path);
    }

    internal void ActivateRevision(DefinitionFile file, Catalog.LoadedWorkflow loaded)
    {
        Remember(file.Version, loaded);
        catalog.Active[file.Id] = file.Version;
        scanned[file.Path] = file.Version;
    }

    internal bool MatchesDraft(string version, WorkflowDraft draft)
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

    internal void Refresh()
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
        InvalidIds = entries.Where(
            pair => pair.Value.Any(
            f => errors.ContainsKey(f.Path))).Select(pair => pair.Key).ToHashSet();
        Diagnostics = errors;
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
            ActivateRevision(file, loaded);
        }
        catch (Exception e) when (DefinitionError(e))
        {
            errors[file.Path] = e.Message;
        }
    }
}
