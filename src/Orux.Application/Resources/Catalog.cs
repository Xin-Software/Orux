using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Text.Json;

namespace Orux.Application.Resources;

/// <summary>Stores workflow definitions and capabilities registered by the host.</summary>
public sealed class Catalog
{
    /// <summary>Carries loaded workflow data.</summary>
    public sealed record LoadedWorkflow(
        string Id,
        string NativeJson,
        WorkflowDesign? Design,
        CallableWorkflow? Contract);
    /// <summary>Gets or sets the load revision.</summary>
    public Func<string, LoadedWorkflow?> LoadRevision { get; set; } = _ => null;
    /// <summary>Gets or sets the callable revisions.</summary>
    public Func<List<string>> CallableRevisions { get; set; } = () => [];
    /// <summary>Gets or sets the read contract.</summary>
    public Func<string, CallableWorkflow?> ReadContract { get; set; } = _ => null;
    /// <summary>Gets or sets the is published.</summary>
    public Func<string, string, bool> IsPublished { get; set; } = (_, _) => false;
    /// <summary>Gets the builtin definitions.</summary>
    public Dictionary<string, LoadedWorkflow> BuiltinDefinitions { get; } = new(
        StringComparer.Ordinal);
    /// <summary>Finds a workflow revision.</summary>
    public LoadedWorkflow? Revision(string? version)
    {
        if (version == null)
            return null;
        return BuiltinDefinitions.GetValueOrDefault(version)
            ?? (version.StartsWith("local-", StringComparison.Ordinal)
                ? LoadRevision(version) : null);
    }
    /// <summary>Checks whether the requested entry exists.</summary>
    public bool Known(string version) => Revision(version) != null;
    /// <summary>Finds the workflow design.</summary>
    public WorkflowDesign? DesignFor(string? version) => Revision(version)?.Design;

    /// <summary>Returns whether the workflow version declares a typed data contract.</summary>
    public bool UsesTypedData(string version) => DesignFor(version)?.Data != null;

    /// <summary>Finds a catalog entry.</summary>
    public object? Entry(string? version) =>
        DesignFor(version) is { } graph ? CatalogContracts.Entry(graph) : null;

    /// <summary>Gets the activities.</summary>
    public Dictionary<string, BlockDescriptor> Activities { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, BlockDescriptor> ActivityTypes { get; } = new(
        StringComparer.Ordinal);
    /// <summary>Registers activity.</summary>
    public void RegisterActivity(BlockDescriptor descriptor)
    {
        if (!Activities.TryAdd(
            descriptor.Kind,
            descriptor) || !ActivityTypes.TryAdd(
            descriptor.NativeType!,
            descriptor))
            throw new InvalidDataException($"Duplicate authorable activity {descriptor.Kind}");
    }

    /// <summary>Checks the requested permission.</summary>
    public bool Grants(BlockDescriptor descriptor) => descriptor.GrantType == null ||
        Resources.Any(r => r.Type == descriptor.GrantType && r.Id == descriptor.GrantId);

    /// <summary>Gets the resource registry and access policy.</summary>
    public CatalogResources Access { get; } = new();

    /// <summary>Checks the catalog policy.</summary>
    public bool Permits(string owner, string key) => Access.Permits(owner, key);

    /// <summary>Tracks the current run, block and visit across asynchronous calls.</summary>
    public readonly AsyncLocal<(string Run, string Block, string Visit)?> CurrentBlock = new();

    /// <summary>Gets the named type revisions available to workflows.</summary>
    public IReadOnlyList<TypeRevision> Types { get; set; } = [];
    /// <summary>Gets the confidential values configured for this host.</summary>
    public ProtectedValues Secrets { get; } = new();
    /// <summary>Gets the store for execution previews.</summary>
    public ExecutionPreviews Previews { get; }
    /// <summary>Initializes an empty catalog with the built-in workflow aliases.</summary>
    public Catalog()
    {
        Previews = new(Secrets);
    }

    private readonly List<ModelChoice> models = [];
    /// <summary>Gets the model choices registered by the host.</summary>
    public IReadOnlyList<ModelChoice> Models => models.AsReadOnly();
    /// <summary>Adds a model choice before the host seals its capabilities.</summary>
    public void RegisterModel(ModelChoice choice)
    {
        EnsureConfigurable();
        if (models.Any(m => m.Id == choice.Id))
            throw new InvalidDataException($"Duplicate model {choice.Id}");
        models.Add(choice);
    }
    private void EnsureConfigurable()
    {
        if (sealedPolicy)
            throw new InvalidOperationException("Host capabilities already sealed");
    }

    private readonly HashSet<string> toolGrants = new(StringComparer.Ordinal);
    private IEnumerable<string> RegisteredGrants => toolGrants.Concat(Access.Execution.Tools.Keys);
    /// <summary>Gets the registered tool grants and historical callable bindings.</summary>
    public IEnumerable<string> ToolGrants => RegisteredGrants.Concat(
        HistoricalContracts().Select(c => c.Binding)).Order(StringComparer.Ordinal);
    /// <summary>Gets the active tool grants.</summary>
    public IEnumerable<string> ActiveToolGrants => RegisteredGrants.Concat(
        ActiveContracts().Select(c => c.Binding)).Order(StringComparer.Ordinal);
    /// <summary>Registers a unique tool grant before policy is sealed.</summary>
    public void RegisterTool(string grant)
    {
        EnsureConfigurable();
        if (Access.Execution.Tools.ContainsKey(grant) || !toolGrants.Add(grant))
            throw new InvalidDataException($"Duplicate tool grant {grant}");
    }
    private bool sealedPolicy;
    /// <summary>Adds all resource metadata supplied by a provider.</summary>
    public void RegisterResources(IResourceProvider provider)
    {
        foreach (Resource resource in provider.Metadata)
            AddResource(resource);
    }

    /// <summary>Gets the limits applied to workflow invocations.</summary>
    public InvocationLimits CallLimits { get; set; } = new();
    /// <summary>Gets callable workflows by binding, including historical revisions.</summary>
    public IReadOnlyDictionary<string, CallableWorkflow> Callables =>
        callables.Values.Concat(HistoricalContracts()).DistinctBy(
            c => c.Binding).ToDictionary(c => c.Binding);
    // A directory refresh can validate mutually referencing files before either is published.
    /// <summary>Gets the pending contracts.</summary>
    public volatile IReadOnlyDictionary<string, CallableWorkflow> PendingContracts =
        new Dictionary<string, CallableWorkflow>();
    /// <summary>Finds the contract for a workflow version.</summary>
    public CallableWorkflow? ContractForVersion(string version) =>
        PendingContracts.GetValueOrDefault(version) ?? BuiltinDefinitions.GetValueOrDefault(
            version)?.Contract ?? (version.StartsWith(
            "local-",
            StringComparison.Ordinal) ? ReadContract(version) : null);
    /// <summary>Looks up a callable workflow by its binding.</summary>
    public bool TryCallable(
        string key,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CallableWorkflow? target)
    {
        if (callables.TryGetValue(key, out target))
            return true;
        int split = key.LastIndexOf('@');
        if (split > 0 && key.StartsWith("workflow:", StringComparison.Ordinal) &&
            ContractForVersion(key[(split + 1)..]) is { } candidate && candidate.Binding == key)
        {
            target = candidate;
            return true;
        }
        return false;
    }
    internal bool HasTool(string key) =>
        toolGrants.Contains(key) || Access.Execution.Tools.ContainsKey(key)
        || TryCallable(key, out _);
    private IEnumerable<CallableWorkflow> HistoricalContracts() =>
        CallableRevisions().Select(ContractForVersion).OfType<CallableWorkflow>();
    private IEnumerable<CallableWorkflow> ActiveContracts() =>
        Active.Values.Select(ContractForVersion).OfType<CallableWorkflow>()
            .Concat(
                ShowExamples ? BuiltinDefinitions.Values.Select(
                v => v.Contract).OfType<CallableWorkflow>() : []).DistinctBy(c => c.Binding);
    private readonly ConcurrentDictionary<string, CallableWorkflow> callables = new(
        StringComparer.Ordinal);
    /// <summary>Validates and registers a workflow as a callable resource and tool.</summary>
    public void RegisterCallable(CallableWorkflow item)
    {
        EnsureConfigurable();
        item = CatalogContracts.Pin(item, Types);
        ValidateCallable(item);
        if (!callables.TryAdd(
            item.Binding,
            item))
            throw new InvalidDataException("duplicate_callable");
        AddResource(
            new Resource(
            "workflow",
            item.Name,
            1,
            item.Revision,
            item.Description)
            { Capabilities = item });
        RegisterTool(item.Binding);
    }

    /// <summary>Validates callable.</summary>
    public void ValidateCallable(CallableWorkflow item)
    {
        CatalogContracts.Validate(item);
        if (callables.TryGetValue(
            item.Binding,
            out CallableWorkflow? configured) && configured.Revision != item.Revision)
            throw new InvalidDataException("callable_conflict");
    }

    /// <summary>Checks resource availability.</summary>
    public bool Available(CallableWorkflow item)
    {
        if (ShowExamples && Builtins.GetValueOrDefault(item.Workflow) == item.Version)
            return true;
        if (!Active.TryGetValue(
            item.Workflow,
            out string? active) || !IsPublished(
            item.Workflow,
            item.Version) ||
            Revision(item.Version)?.Id != item.Workflow)
            return false;
        return ContractForVersion(item.Version)?.Binding != item.Binding || DesignFor(
            active)?.Callable != null;
    }

    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; private set; } = new();

    /// <summary>Gets or sets the run policy revision.</summary>
    public string RunPolicyRevision { get; private set; } = "";
    private string? policyEndpoint;
    /// <summary>Computes the revision with the supplied changes.</summary>
    public string RevisionWith(IEnumerable<Resource> execution) =>
        CatalogContracts.Revision(
            Access.StaticResources.Where(r => r.Type != "provider").Concat(execution),
            policyEndpoint,
            Limits);

    /// <summary>Publishes the available execution environments.</summary>
    public void PublishEnvironments(ExecutionResources next, string revision)
    {
        Access.Execution = next;
        RunPolicyRevision = revision;
    }

    /// <summary>Prevents further changes to the policy.</summary>
    public void SealPolicy(string? endpoint, ExecutionLimits limits)
    {
        sealedPolicy = true;
        policyEndpoint = endpoint;
        Limits = limits;
        RunPolicyRevision = RevisionWith(Access.Execution.Entries.Values);
    }

    /// <summary>Finds the resource for a tool.</summary>
    public Resource? ToolResource(string key) =>
        Access.Find("tool", key);

    /// <summary>Finds the revision of a tool.</summary>
    public string? ToolRevision(string key) =>
        TryCallable(key, out CallableWorkflow? callable)
            ? callable.Revision : ToolResource(key)?.Revision;

    /// <summary>Gets visible tools.</summary>
    public IEnumerable<Resource> DiscoverTools(string owner) =>
        CatalogContracts.Tools(this, owner);

    /// <summary>Gets all registered resources.</summary>
    public IEnumerable<Resource> Resources => Access.Registered;
    /// <summary>Registers a resource with an optional explicit discovery grant.</summary>
    public void AddResource(Resource resource, bool requiresExplicitGrant = false)
    {
        if (sealedPolicy || !Access.Register(resource, requiresExplicitGrant))
            throw new InvalidOperationException(
                $"Resource registration failed: {resource.Type}/{resource.Id}");
    }

    /// <summary>Gets the resources and available callable workflows visible to an owner.</summary>
    public IEnumerable<Resource> Discover(string owner) => Resources.Where(
        r => r.Capabilities is not CallableWorkflow callable || Available(callable)).Concat(
        ActiveContracts()
        .Where(
            c => (Active.GetValueOrDefault(
            c.Workflow) ?? (ShowExamples ? Builtins.GetValueOrDefault(
            c.Workflow) : null)) == c.Version && Available(c))
        .Select(
            c => new Resource(
            "workflow",
            c.Name,
            1,
            c.Revision,
            c.Description)
            { Capabilities = c })).Where(
            r => Permits(
            owner,
            r.Type + "/" + r.Id))
        .OrderByDescending(r => r.Type == "skill");

    /// <summary>Maps published workflow identifiers to active revisions.</summary>
    public readonly ConcurrentDictionary<string, string> Active = new();
    /// <summary>Gets the builtins.</summary>
    public IReadOnlyDictionary<string, string> Builtins => definitions;
    /// <summary>Indicates whether show examples applies.</summary>
    public bool ShowExamples { get; set; } = true;
    /// <summary>Returns whether a built-in workflow alias is registered.</summary>
    public bool Supports(string name) => definitions.ContainsKey(name);
    /// <summary>Gets the currently visible workflow names.</summary>
    public IReadOnlyCollection<string> Names => Active.Keys.Concat(
        ShowExamples ? definitions.Keys : []).Distinct().Order().ToArray();
    private readonly Dictionary<string, string> definitions = new()
    {
        ["echo"] = "orux-echo-v2",
        ["confirm"] = "orux-confirm-v2"
    };
    /// <summary>Registers a built-in workflow alias and its version.</summary>
    public void Register(string name, string version)
    {
        EnsureConfigurable();
        definitions.Add(name, version);
    }
    /// <summary>Resolves a workflow name to its active or visible built-in version.</summary>
    public string Version(string name)
    {
        if (Active.TryGetValue(name, out string? managed))
            return managed;
        return ShowExamples && definitions.TryGetValue(name, out string? version)
            ? version : throw new ApiError(422, "unknown_workflow");
    }
}

/// <summary>Carries execution resources data.</summary>
public sealed record ExecutionResources(
    Dictionary<(string Type, string Id), Resource> Entries,
    Dictionary<string, IRegisteredTool> Tools,
    HashSet<string> Grants)
{
    /// <summary>Resolves tool.</summary>
    public IRegisteredTool? ResolveTool(IEnumerable<IRegisteredTool> tools, string binding) =>
        Tools.GetValueOrDefault(binding)
            ?? tools.SingleOrDefault(tool => tool.Binding == binding);

    /// <summary>Gets the restricted.</summary>
    public HashSet<string> Restricted { get; } =
        Entries.Keys.Select(k => k.Type + "/" + k.Id).ToHashSet();
}

/// <summary>Tracks installed resources and the grants required for access.</summary>
public sealed class CatalogResources
{
    private volatile Dictionary<(string Type, string Id), Resource> entries = [];
    /// <summary>Gets or sets the providers.</summary>
    public IProviderLifecycle? Providers { get; set; }
    /// <summary>Gets or sets the brain commands.</summary>
    public IBrainCommands? BrainCommands { get; set; }
    /// <summary>Holds the current execution resources.</summary>
    public volatile ExecutionResources Execution = new([], [], []);
    /// <summary>Gets or sets the refresh environments.</summary>
    public Action<Action<ExecutionResources>>? RefreshEnvironments { get; set; }
    /// <summary>Gets the static resources.</summary>
    public IEnumerable<Resource> StaticResources => entries.Values;
    internal IEnumerable<Resource> Registered => entries.Values.Concat(Execution.Entries.Values);
    /// <summary>Finds a matching resource.</summary>
    public Resource? Find(string type, string id) =>
        entries.GetValueOrDefault((type, id)) ?? Execution.Entries.GetValueOrDefault((type, id));

    internal bool Register(Resource resource, bool requiresExplicitGrant)
    {
        if (Execution.Entries.ContainsKey((resource.Type, resource.Id))
            || !entries.TryAdd((resource.Type, resource.Id), resource))
            return false;
        if (requiresExplicitGrant)
            explicitGrants.Add(resource.Type + "/" + resource.Id);
        return true;
    }

    /// <summary>Replaces providers.</summary>
    public void ReplaceProviders(IEnumerable<Resource> providers)
    {
        var next = entries.Where(pair => pair.Key.Type != "provider").ToDictionary();
        foreach (Resource provider in providers)
            next.Add(("provider", provider.Id), provider);
        entries = next;
    }

    /// <summary>Gets or sets the owner.</summary>
    public string? Owner { get; private set; }
    private HashSet<string>? resources;

    /// <summary>Applies the supplied configuration.</summary>
    public void Configure(string owner, IReadOnlySet<string>? grants)
    {
        Owner = owner;
        resources = grants?.ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Returns the matching definition.</summary>
    public IReadOnlySet<string>? For(string owner) =>
        Owner == null || owner == Owner ? resources : FrozenSet<string>.Empty;

    internal bool Permits(string owner, string key) =>
        For(owner)?.Contains(key) ?? DefaultAccess(key);

    private bool DefaultAccess(string key)
    {
        ExecutionResources snapshot = Execution;
        return !explicitGrants.Contains(key)
            && (!snapshot.Restricted.Contains(key) || snapshot.Grants.Contains(key));
    }

    private readonly HashSet<string> explicitGrants = [];
}

/// <summary>Resolves pinned workflow inputs and outputs.</summary>
public static class CatalogContracts
{
    internal static object Entry(WorkflowDesign graph) =>
        new
        {
            graph.Entry.Kind,
            graph.Entry.Title,
            graph.Entry.Text,
            inputSchema = InputSchema(graph),
            options = graph
                .Entry.Routes.Where(r => r.Id is not ("failed" or "operational"))
                .Select(
                    r => new
                    {
                        r.Id,
                        r.Label,
                        value = graph.Data != null && graph.Entry.Kind == "Choice"
                            ? r.Id
                            : r.Label
                    }),
        };

    private static JsonElement? InputSchema(WorkflowDesign graph)
    {
        if (graph.Data == null)
            return null;
        return graph.Callable?.Input.Contract
            ?? (graph.Entry.Kind == "Text input" ? graph.Entry.ResponseSchema : null);
    }

    internal static CallableWorkflow Pin(CallableWorkflow item, IReadOnlyList<TypeRevision> types)
    {
        if (item.Input?.Contract != null || item.Outcomes != null)
        {
            Dictionary<string, JsonElement> definitions = NamedTypes.Definitions(types);
            item = item with
            {
                Input = item.Input?.Pin(definitions) ?? throw new InvalidDataException(
                    "Missing input contract."),
                Outcomes = item.Outcomes == null ? null : WorkflowOutcome.Pin(
                    item.Outcomes,
                    definitions)
            };
        }
        return item;
    }

    internal static void Validate(CallableWorkflow item)
    {
        if (!ValidIdentity(item) || item.Input == null || item.Outcomes == null
            || !ValidGrants(item))
            throw new InvalidDataException("invalid_callable");
        item.Input.CheckSchema();
        if (item.Input.Type != "schema")
            throw new InvalidDataException("Named outcomes require a schema-based input contract.");
        _ = WorkflowOutcome.Pin(item.Outcomes, new Dictionary<string, JsonElement>());
    }

    private static bool ValidIdentity(CallableWorkflow item)
    {
        if (!WorkflowDesign.Identifier(item.Name) || !WorkflowDesign.Identifier(item.Workflow))
            return false;
        if (string.IsNullOrEmpty(item.Version) || item.Version.Length > 128 || !item.Version.All(
            c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            return false;
        return !string.IsNullOrWhiteSpace(item.Description) && item.Description.Length <= 512;
    }

    private static bool ValidGrants(CallableWorkflow item) =>
        item.Grants is { Length: <= 128 } && !item.Grants.Any(
            g => string.IsNullOrEmpty(g) || !g.Contains('/') || g.Length > 192);

    internal static string Revision(
        IEnumerable<Resource> resources,
        string? endpoint,
        ExecutionLimits limits)
    {
        var inputs = resources.OrderBy(r => r.Type)
            .ThenBy(r => r.Id)
            .Select(r => new { r.Type, r.Id, r.Revision });
        // Rates and allowances apply at admission. Changing them must not invalidate sessions.
        limits = limits with { Weekly = null };
        byte[] policy = JsonSerializer.SerializeToUtf8Bytes(new { inputs, endpoint, limits });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(policy));
    }

    internal static IEnumerable<Resource> Tools(Catalog catalog, string owner)
    {
        foreach (Resource resource in catalog.Discover(owner))
        {
            if (resource.Capabilities is ToolDescriptor)
                yield return resource;
        }
    }

    internal static ToolDescriptor? SelectedTool(this Catalog catalog, WorkflowRow row)
    {
        ActivityField? field = catalog.Activities.GetValueOrDefault(
            row.Kind)?.Configuration?.FirstOrDefault(
            f => f.ResourceType == "tool");
        if (field == null || row.Configuration?.GetValueOrDefault(
            field.Name) is not { ValueKind: JsonValueKind.String } value)
            return null;
        string key = value.GetString()!;
        return catalog.ToolResource(key)?.Capabilities as ToolDescriptor;
    }

    /// <summary>Pins tool.</summary>
    public static PinnedToolContract? PinTool(this Catalog catalog, WorkflowRow row)
    {
        if (catalog.SelectedTool(row) is not { } descriptor)
            return null;
        ActivityField field = catalog.Activities[row.Kind].Configuration!.Single(
            f => f.ResourceType == "tool");
        string key = row.Configuration![field.Name].GetString()!;
        string revision = catalog.ToolRevision(key)!;
        return new(
            key,
            revision,
            descriptor.InputSchema,
            descriptor.OutputSchema,
            descriptor.Implementation == "mxc");
    }
}
