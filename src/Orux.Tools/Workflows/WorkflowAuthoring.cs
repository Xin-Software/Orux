using Xin.Libs.Framework;
using Orux.Application.Sessions.Commands;
using Orux.Application.Workflows.Queries;
using Orux.Application.Workflows.Commands;
using Orux.Application;
using Orux.Application.Brain;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text;
using System.Text.Json;
using static Orux.Workflows.WorkflowDefinitionFiles;

namespace Orux.Workflows;

public sealed partial class WorkflowLibrary
{
    private static string Id(JsonElement p) =>
        Fields.Text(p, "id", 64) is { } id && WorkflowDesign.Identifier(id)
            ? id
            : throw new ApiError(422, "invalid_workflow_id");

    private object? Projection(string? version) => catalog.DesignFor(version) is { } g ? g : null;

    /// <summary>Installs a trusted template with the same revision checks as an editor.</summary>
    public async Task<string> InstallTemplate(
        string id,
        JsonElement design,
        WorkflowDraft? existing,
        bool discardOnFailure)
    {
        await changes.WaitAsync();
        try
        {
            await Refresh();
            WorkflowDraft? current = queries.Get<DraftQuery, WorkflowDraft?>(new(id)).Require();
            if (catalog.Active.ContainsKey(id) || current?.Revision != existing?.Revision)
                throw new ApiError(409, "workflow_changed");
            WorkflowDesign model = new DraftEditor(catalog, commands).Decode(design, id);
            WorkflowDraft draft = current ?? commands.Send<SaveDraftCommand, WorkflowDraft>(
                    new(id, 0, null, design)).Require();
            try
            {
                using IDisposable? publication = BeginPublication(catalog);
                return (await Publish(null, draft, PrepareDraft(model))).Basis!;
            }
            catch (ApiError)
            {
                if (discardOnFailure)
                    commands.Send<DiscardDraftCommand, int>(new(id, draft.Revision)).Require();
                throw;
            }
        }
        finally
        {
            changes.Release();
        }
    }

    private async Task<RunSession> TestSession(
        DefinitionFile file,
        string owner,
        string? workspace,
        string? environment = null)
    {
        string version = await StageDraft(file);
        return commands.Send<CreateSessionCommand, RunSession>(
            new(owner, file.Id, version, workspace, environment)).Require();
    }

    private DefinitionFile PrepareDraft(WorkflowDesign model)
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

    private Task<string> StageDraft(DefinitionFile file)
    {
        Catalog.LoadedWorkflow prepared = Parse(file.Body, file.Version);
        commands.Send<RecordDefinitionCommand, int>(new(file, false)).Require();
        Remember(file.Version, prepared);
        return Task.FromResult(file.Version);
    }

    /// <summary>Performs a workflow library or authoring action for an owner.</summary>
    public Task<object> Manage(string action, JsonElement p, string owner) =>
        Manage(action, p, owner, null);

    /// <summary>Checks delegated publication against the authenticated grant.</summary>
    public Task<object> Manage(
        string action,
        JsonElement p,
        string owner,
        string? grant) => Manage(action, p, owner, grant, null);

    /// <summary>Rechecks the originating activation when a brain revises a procedure.</summary>
    public async Task<object> Manage(
        string action,
        JsonElement p,
        string owner,
        string? grant,
        string? brainRun)
    {
        await changes.WaitAsync();
        try
        {
            await Refresh();
            if (grant != null)
                return await ManagedAction(action, p, grant, brainRun);
            var editor = new WorkflowEditor(catalog);
            return action switch
            {
                "bindings" or "contracts" => editor.Inspect(action, p, owner),
                "list" => editor.List(owner, queries, diagnostics),
                "tool-test-session" => await TestSession(
                    PrepareDraft(editor.ToolTest(p, owner)),
                    owner,
                    Fields.Text(p, "workspaceId", 64),
                    Fields.Text(p, "environmentId", 64)),
                _ => await ManageDraft(action, p, owner),
            };
        }
        catch (Exception e) when (DefinitionError(e) && e is not ApiError)
        {
            throw new ApiError(422, e.Message);
        }
        finally
        {
            changes.Release();
        }
    }

    private async Task<object> ManageDraft(string action, JsonElement p, string owner)
    {
        string id = Id(p);
        string? active = catalog.Active.GetValueOrDefault(id);
        WorkflowDraft? draft = queries.Get<DraftQuery, WorkflowDraft?>(new(id)).Require();
        long expected = Fields.Number(p, "revision", 0);
        string? basis =
            p.TryGetProperty("published", out JsonElement pv) && pv.ValueKind == JsonValueKind.Null
                ? null
                : Fields.Text(p, "published", 100);
        if (action == "get")
            return Preview(id, active, draft);
        if (action == "revision")
            return Revision(p, id);
        if ((draft?.Revision ?? 0) != expected || basis != active)
            throw new ApiError(409, "workflow_changed");
        if (action == "save")
            return new DraftEditor(catalog, commands).Save(p, id, draft, active, expected);
        if (action == "discard")
        {
            commands.Send<DiscardDraftCommand, int>(new(id, expected)).Require();
            return new { discarded = true };
        }
        if (action == "rebase" && draft != null)
            return commands.Send<SaveDraftCommand, WorkflowDraft>(
                    new(id, expected, active, draft.Design)).Require();
        if (action == "unpublish")
            return await Unpublish(id, draft, active, expected);
        return await RunOrPublish(
            action,
            p,
            owner,
            id,
            active,
            draft ?? throw new ApiError(404, "unknown_draft"));
    }

    private object Preview(string id, string? active, WorkflowDraft? draft)
    {
        return new
        {
            id,
            published = active,
            draft,
            design = Projection(
                active ?? (catalog.ShowExamples ? catalog.Builtins.GetValueOrDefault(id) : null)),
            models = catalog.Models.Where(
                m => WorkflowDesign.ModelAllowed(m, id)).Select(m => m.Id).ToArray(),
            history = queries.Get<HistoryVersionsQuery, List<string>>(new(id)).Require(),
        };
    }

    private object Revision(JsonElement p, string id)
    {
        string v = Fields.Text(p, "version", 100) ?? "";
        if (!queries.Get<IsPublishedQuery, bool>(new(id, v)).Require())
            throw new ApiError(404, "unknown_revision");
        Catalog.LoadedWorkflow loaded = catalog.Revision(v)
            ?? throw new ApiError(422, "workflow_projection_unavailable");
        JsonElement native = JsonSerializer.Deserialize<JsonElement>(loaded.NativeJson);
        return new { design = loaded.Design, native };
    }

    private async Task<object> Unpublish(
        string id,
        WorkflowDraft? draft,
        string? active,
        long expected)
    {
        WorkflowFileReference file =
            queries.Get<FilesQuery, List<WorkflowFileReference>>(
                    new()).Require().SingleOrDefault(f => f.Id == id)
            ?? throw new ApiError(404, "unknown_workflow");
        JsonElement design =
            draft?.Design
            ?? JsonSerializer.SerializeToElement(
                Projection(active)
                    ?? throw new ApiError(422, "workflow_projection_unavailable"),
                WorkflowDesign.Json);
        if (invalidIds.Contains(id) || diagnostics.ContainsKey(file.Path))
            throw new ApiError(409, "file_changed");
        commands.Send<SaveDraftCommand, WorkflowDraft>(new(id, expected, null, design)).Require();
        File.Delete(file.Path);
        await Refresh();
        return new { unpublished = true };
    }

    private async Task<object> RunOrPublish(
        string action,
        JsonElement p,
        string owner,
        string id,
        string? active,
        WorkflowDraft draft)
    {
        WorkflowDesign model = draft.Design.Deserialize<WorkflowDesign>(WorkflowDesign.Json)!;
        using IDisposable? publication = action == "publish" ? BeginPublication(catalog) : null;
        if (action == "check")
            return new { errors = model.Check(catalog) };
        if (action is not ("publish" or "try"))
            throw new ApiError(404, "unknown_action");
        DefinitionFile file = PrepareDraft(model);
        if (action == "try")
            return await TestSession(
                file,
                owner,
                Fields.Text(p, "workspaceId", 64),
                Fields.Text(p, "environmentId", 64));
        return await Publish(active, draft, file);
    }

    private async Task<WorkflowDraft> Publish(
        string? active,
        WorkflowDraft draft,
        DefinitionFile file,
        ManagedPublication? publication = null)
    {
        (string id, string version, string body, string path) = file;
        if (publication != null && version == active)
            throw new ApiError(409, "unchanged_workflow");
        Catalog.LoadedWorkflow prepared = Parse(body, version);
        if (draft.Basis != active || invalidIds.Contains(id) || diagnostics.ContainsKey(path))
            throw new ApiError(409, "publication_conflict");
        WorkflowDraft published = await WriteDefinition(
            file,
            active,
            replace =>
            {
                if (publication != null)
                    return managed.Publish(
                        file,
                        draft,
                        publication,
                        replace);
                replace();
                return commands.Send<PublishDraftCommand, WorkflowDraft>(
                        new(file, draft)).Require();
            });
        Remember(version, prepared);
        catalog.Active[id] = version;
        scanned[path] = version;
        return published;
    }
}

internal sealed class DraftEditor(Catalog catalog, ICommandBus commands)
{
    internal object Save(
        JsonElement p,
        string id,
        WorkflowDraft? draft,
        string? active,
        long expected)
    {
        WorkflowDesign graph = Read(p, id, draft, active);
        return commands.Send<SaveDraftCommand, WorkflowDraft>(new(
            id,
            expected,
            draft == null ? active : draft.Basis,
            JsonSerializer.SerializeToElement(graph, WorkflowDesign.Json))).Require();
    }

    internal WorkflowDesign Read(
        JsonElement p,
        string id,
        WorkflowDraft? draft,
        string? active)
    {
        JsonElement data = p.GetProperty("design");
        CheckVersion(p, draft, active);
        return Decode(data, id);
    }

    internal WorkflowDesign Decode(JsonElement data, string id)
    {
        WorkflowDesign graph =
            data.Deserialize<WorkflowDesign>(WorkflowDesign.Json)
            ?? throw new ApiError(422, "invalid_draft");
        if (graph.Id != id || graph.Title == null || graph.Start == null)
            throw new ApiError(422, "invalid_draft");
        if (graph.Rows is null or { Length: > 64 } || graph.Rows.Any(InvalidRow))
            throw new ApiError(422, "invalid_draft");
        if (graph.Rows.Select(r => r.Id).Distinct().Count() != graph.Rows.Length
            || Encoding.UTF8.GetByteCount(data.GetRawText()) > 32000)
            throw new ApiError(422, "invalid_draft");
        catalog.Secrets.Reject(data.GetRawText());
        return graph;
    }

    private void CheckVersion(JsonElement p, WorkflowDraft? draft, string? active)
    {
        WorkflowDesign? previous = draft?.Design.Deserialize<WorkflowDesign>(
            WorkflowDesign.Json) ?? catalog.DesignFor(active);
        if ((previous?.Data != null || previous?.LocalTypes != null ||
            previous?.Callable?.Input?.Contract != null) && Fields.Number(p, "dataVersion", 0) != 2)
            throw new ApiError(409, "typed_workflow_editor_required");
    }

    private bool InvalidRow(WorkflowRow r)
    {
        if (r == null || !WorkflowDesign.Identifier(r.Id)
            || !catalog.Activities.ContainsKey(r.Kind))
            return true;
        return r.Title == null || r.Text == null || r.Routes == null || r.Routes.Any(
            e => e == null || !WorkflowDesign.Identifier(e.Id) || e.Label == null);
    }
}

file sealed class WorkflowEditor(Catalog catalog)
{
    internal object Inspect(string action, JsonElement p, string owner)
    {
        Fields.Object(p, "design", "activity", "schema", "after", "outcome", "recovery");
        WorkflowDesign? graph =
            p.GetProperty("design").Deserialize<WorkflowDesign>(WorkflowDesign.Json);
        if (graph?.Data == null || graph.Rows is not { Length: > 0 and <= 64 }
            || graph.Rows.Any(r => r == null || r.Routes == null) ||
            graph.Rows.Select(r => r.Id).Distinct().Count() != graph.Rows.Length)
            throw new ApiError(422, "invalid_typed_design");
        try
        {
            graph = graph.PinTypes(catalog);
            string? activity = Fields.Text(p, "activity", 64);
            WorkflowRow selected = graph.Rows.SingleOrDefault(
                r => r.Id == activity) ?? throw new ApiError(422, "unknown_activity");
            var typedWorkflow = new TypedWorkflow(graph, catalog);
            HashSet<string> allowed =
                catalog.DiscoverTools(owner).Select(t => t.Id).ToHashSet();
            foreach (WorkflowRow r in graph.Rows)
                if (catalog.PinTool(r) is { } tool && !allowed.Contains(tool.Binding))
                    throw new ApiError(403, "tool_unavailable");
            return action == "contracts"
                ? Contracts(graph, selected, typedWorkflow)
                : new BindingQuery(catalog, graph, selected, typedWorkflow).Bindings(p, activity);
        }
        catch (InvalidDataException e)
        {
            throw new ApiError(422, e.Message);
        }
    }

    private object Contracts(
        WorkflowDesign graph,
        WorkflowRow selected,
        TypedWorkflow typedWorkflow)
    {
        BlockDescriptor descriptor = catalog.Activities[selected.Kind];
        ValueSchema? left = selected.Kind == "Condition"
            && selected.Value?.Source is { Length: > 0 } key
                ? typedWorkflow.SourceSchema(key)
                : null;
        return new
        {
            input = left != null && left.Type is not ("object" or "array")
                ? TypedWorkflow.Comparison(left).Document
                : typedWorkflow.Input(selected)?.Document,
            operators = left == null ? null : TypedWorkflow.Operators(left),
            output = typedWorkflow.IndependentOutputs(
                selected) ? (JsonElement?)null : typedWorkflow.Output(selected).Document,
            outputPorts = typedWorkflow.OutputContracts(selected),
            configuration = descriptor.Configuration,
            failure = TypedWorkflow.Failure.Document,
            inferenceSettings = selected.IsAi ? TypedWorkflow.Settings.ToDictionary(
                k => k.Key,
                k => k.Value.Document) : null,
            recoveryInput = SupportsRecovery(selected.Kind) && selected.Right == null
                ? typedWorkflow.Input(selected)?.Document
                : (JsonElement?)null,
            operationalContinuationRequired = false,
            implicitDestination = ImplicitDestination(graph, selected),
            outcomes = typedWorkflow
                .DeclaredOutcomes(selected)
                .Select(o => o.Id)
                .Append("operational")
                .Distinct(),
            declaredOutcomes = typedWorkflow.DeclaredOutcomes(selected),
        };
    }

    private static bool SupportsRecovery(string kind) => kind switch
    {
        "Workflow Input" or "Return" or "Parallel" or "Join" => false,
        "Merge" or "Race" or "Loop" or "Cancel" => false,
        "Wait for settlement" => false,
        _ => true,
    };

    internal object List(
        string owner,
        IQueryBus queries,
        Dictionary<string, string> diagnostics)
    {
        return new
        {
            workflows = catalog.Names.Concat(queries.Get<DraftIdsQuery, List<string>>(
                    new()).Require()).Distinct().Order().ToArray(),
            diagnostics,
            blocks = BlockDescriptor.Available(catalog),
            providers = catalog.Discover(owner)
                .Where(r => r.Type == "provider" && r.Capabilities != null),
            models = catalog.Models,
            assistantPreviews = true,
            dataVersion = 2,
            contextStructure = ContextContract.Structure,
            types = catalog.Types,
            toolDescriptors = catalog.DiscoverTools(owner),
            tools = catalog.ActiveToolGrants.Where(t => Permitted(owner, t)),
            callables = catalog.Discover(owner).Select(r => r.Capabilities)
                .OfType<CallableWorkflow>().ToDictionary(
                c => c.Binding,
                c => new
                {
                    c.Name,
                    c.Description,
                    c.Version,
                    c.Input,
                    c.Outcomes,
                    inputSchema = c.Input.Schema(),
                    c.Grants,
                }),
            resources = catalog.Discover(owner).Select(r => r.Type + "/" + r.Id),
        };
    }

    private bool Permitted(string owner, string t)
    {
        if (catalog.TryCallable(t, out CallableWorkflow? target))
            return catalog.Permits(owner, "workflow/" + target.Name)
                && catalog.Available(target)
                && (catalog.Active.GetValueOrDefault(target.Workflow) ?? target.Version)
                    == target.Version;
        return catalog.Permits(owner, "tool/" + t);
    }

    internal WorkflowDesign ToolTest(JsonElement p, string owner)
    {
        Fields.Object(p, "tool", "workspaceId", "environmentId");
        string? key = Fields.Text(p, "tool", 256);
        Resource tool = catalog.DiscoverTools(owner).SingleOrDefault(t => t.Id == key)
            ?? throw new ApiError(403, "tool_unavailable");
        BlockDescriptor block = catalog.Activities.Values.SingleOrDefault(
            d => d.Configuration?.Any(f => f.ResourceType == "tool") == true)
            ?? throw new ApiError(422, "tool_activity_unavailable");
        ActivityField field = block.Configuration!.Single(f => f.ResourceType == "tool");
        ToolDescriptor contract = tool.Capabilities as ToolDescriptor ?? throw new ApiError(
            422,
            "tool_contract_unavailable");
        var graph = new WorkflowDesign(
            "tool-test",
            "Test " + tool.Id,
            "request",
        [
            new("request", "Tool arguments", "Workflow Input", "", [new("done", "Done", "invoke")]),
            new(
                "invoke",
                tool.Id,
                block.Kind,
                "",
                [new("Done", "Done", "ret")],
                Configuration: new()
                {
                    [field.Name] = JsonSerializer.SerializeToElement(key)
                },
                Value: new("reference", Source: "ports.request.done")),
            new(
                "ret",
                "Return",
                "Return",
                "",
                [new("done", "Done", "$finish")],
                Value: new("reference", Source: "ports.invoke.Done"),
                Outcome: "done"),
        ],
            Callable: new(
            "Test " + tool.Id,
            new("schema", Contract: contract.InputSchema),
            [],
            [new("done", "Done", contract.OutputSchema)]),
            Data: new(2, []),
            Scheduling: "explicit");
        return graph;
    }

    private static string? ImplicitDestination(WorkflowDesign graph, WorkflowRow selected)
    {
        if (selected.Kind is "Return" or "Parallel" || selected.Routes.Any(
            route => route.Id == "operational"))
            return null;
        if (selected.Routes.Length == 1)
            return selected.Routes[0].To;
        if (graph.Rows.Any(row => row.Routes.Any(route => route?.To == null)) ||
            graph.Rows.Select(row => row.Id).Distinct().Count() != graph.Rows.Length)
            return null;
        try
        {
            return ControlFlow.For(graph).Derived.GetValueOrDefault(selected.Id)?.To;
        }
        catch (InvalidDataException)
        {
            return null;
        } // Incomplete draft.
    }
}

file sealed class BindingQuery(
    Catalog catalog,
    WorkflowDesign graph,
    WorkflowRow selected,
    TypedWorkflow typedWorkflow)
{
    internal object Bindings(JsonElement p, string? activity)
    {
        ValueSchema destination = ValueSchema.Compile(
            p.GetProperty("schema"),
            NamedTypes.Definitions(catalog.Types, graph.LocalTypes));
        var bindings = new List<object>();
        var sources = new BindingSources(bindings, destination);
        if (p.TryGetProperty(
            "recovery",
            out JsonElement recovery) && recovery.ValueKind == JsonValueKind.True)
            sources.Add("error", TypedWorkflow.Failure);
        if (graph.Callable != null)
            sources.Add(
            "input",
            ValueSchema.Compile(JsonSerializer.SerializeToElement(graph.Callable.Input.Schema())));
        HashSet<string> available = Available(p, activity, recovery);
        foreach (WorkflowVariable v in graph.Data!.Variables)
            if (available.Contains(v.Key) || v.InitialValue.ValueKind != JsonValueKind.Undefined)
                sources.Add(v.Key, ValueSchema.Compile(v.Schema));
        AddOutputs(sources, available);
        return bindings;
    }

    private void AddOutputs(BindingSources sources, HashSet<string> available)
    {
        foreach (WorkflowRow r in graph.Rows)
            foreach (WorkflowRoute route in r.Routes)
                if (available.Contains(TypedWorkflow.PortKey(r, route.Id)))
                    sources.Add(
                    TypedWorkflow.PortKey(r, route.Id),
                    typedWorkflow.Output(r, route.Id));
        foreach (WorkflowRow? r in graph.Rows.Where(
            r => !typedWorkflow.IndependentOutputs(r)
                && available.Contains(r.Id)))
            sources.Add(r.Id, typedWorkflow.Output(r));
        foreach (WorkflowRow? r in graph.Rows.Where(
            r => available.Contains("failure." + r.Id)))
            sources.Add("failure." + r.Id, TypedWorkflow.Failure);
    }

    private HashSet<string> Available(JsonElement p, string? activity, JsonElement recovery)
    {
        HashSet<string> keys = graph.Rows.Select(r => r.Id).ToHashSet();
        HashSet<string> available = [];
        if (keys.Contains(graph.Start) && graph.Rows.All(
            r => r.Routes.All(e => e != null && (e.To == "$finish" || keys.Contains(e.To!)))))
            WorkflowConnections.Validate(
                graph,
                catalog,
                (r, before) =>
            {
                if (r.Id == activity)
                    available.UnionWith(before);
            },
                recovery.ValueKind == JsonValueKind.True).ToArray();
        if (p.TryGetProperty(
            "after",
            out JsonElement after) && after.ValueKind == JsonValueKind.True && activity != null)
        {
            string? outcome = Fields.Text(p, "outcome", 64);
            if (outcome != null && !selected.Routes.Any(route => route.Id == outcome))
                throw new ApiError(422, "unknown_outcome");
            available = TypedWorkflow.OnOutcome(selected, outcome ?? "done", available);
        }
        return available;
    }
}

file sealed class BindingSources(List<object> bindings, ValueSchema destination)
{
    internal void Add(string name, ValueSchema source)
    {
        if (bindings.Count >= 512)
            return;
        bindings.Add(
            new
            {
                source = name,
                schema = source.Document,
                compatible = source.AssignableTo(destination),
            });
        if ((source.Type == "context" ? ContextContract.Structure : source.Document)
            .TryGetProperty("properties", out JsonElement properties))
            foreach (JsonProperty property in properties.EnumerateObject())
                if (source.Property(property.Name) is { } child)
                    Add(name + "." + property.Name, child);
    }
}
