using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Text.Json;

namespace Orux.Core;

/// <summary>Stores workflow definitions and capabilities registered by the host.</summary>
public sealed class Catalog
{
    internal sealed record LoadedWorkflow(
        string Id,
        string Body,
        WorkflowDesign? Design,
        CallableWorkflow? Contract
    );
    internal Func<string, LoadedWorkflow?> LoadRevision { get; set; } = _ => null;
    internal Func<List<string>> CallableRevisions { get; set; } = () => [];
    internal Func<string, CallableWorkflow?> ReadContract { get; set; } = _ => null;
    internal Func<string, string, bool> IsPublished { get; set; } = (_, _) => false;
    internal Dictionary<string, LoadedWorkflow> BuiltinDefinitions { get; } = new(
        StringComparer.Ordinal
    );
    internal LoadedWorkflow? Revision(string? version)
    {
        if (version == null)
            return null;
        return BuiltinDefinitions.GetValueOrDefault(version)
            ?? (version.StartsWith("local-", StringComparison.Ordinal)
                ? LoadRevision(version) : null);
    }
    internal bool Known(string version) => Revision(version) != null;
    internal WorkflowDesign? DesignFor(string? version) => Revision(version)?.Design;

    /// <summary>Returns whether the workflow version declares a typed data contract.</summary>
    public bool UsesTypedData(string version) => DesignFor(version)?.Data != null;

    internal object? Entry(string? version) =>
        DesignFor(version) is { } graph ? CatalogContracts.Entry(graph) : null;

    internal Dictionary<string, BlockDescriptor> Activities { get; } = new(StringComparer.Ordinal);
    internal Dictionary<string, BlockDescriptor> ActivityTypes { get; } = new(
        StringComparer.Ordinal
    );
    internal void RegisterActivity(BlockDescriptor descriptor)
    {
        if (!Activities.TryAdd(
            descriptor.Kind,
            descriptor
        ) || !ActivityTypes.TryAdd(
            descriptor.NativeType!,
            descriptor
        ))
            throw new InvalidDataException($"Duplicate authorable activity {descriptor.Kind}");
    }

    internal bool Grants(BlockDescriptor descriptor) => descriptor.GrantType == null ||
        Resources.Any(r => r.Type == descriptor.GrantType && r.Id == descriptor.GrantId);

    internal CatalogResources Access { get; } = new();

    internal bool Permits(string owner, string key) => Access.Permits(owner, key);

    internal readonly AsyncLocal<(string Run, string Block, string Visit)?> CurrentBlock = new();

    /// <summary>Gets the named type revisions available to workflows.</summary>
    public IReadOnlyList<TypeRevision> Types { get; internal set; } = [];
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
        HistoricalContracts().Select(c => c.Binding)
    ).Order(StringComparer.Ordinal);
    internal IEnumerable<string> ActiveToolGrants => RegisteredGrants.Concat(
        ActiveContracts().Select(c => c.Binding)
    ).Order(StringComparer.Ordinal);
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
        foreach (Resource resource in provider.Metadata) AddResource(resource);
    }

    /// <summary>Gets the limits applied to workflow invocations.</summary>
    public InvocationLimits CallLimits { get; internal set; } = new();
    /// <summary>Gets callable workflows by binding, including historical revisions.</summary>
    public IReadOnlyDictionary<string, CallableWorkflow> Callables =>
        callables.Values.Concat(HistoricalContracts()).DistinctBy(
            c => c.Binding
        ).ToDictionary(c => c.Binding);
    // A directory refresh can validate mutually referencing files before either is published.
    internal volatile IReadOnlyDictionary<string, CallableWorkflow> PendingContracts =
        new Dictionary<string, CallableWorkflow>();
    internal CallableWorkflow? ContractForVersion(string version) =>
        PendingContracts.GetValueOrDefault(version) ?? BuiltinDefinitions.GetValueOrDefault(
            version
        )?.Contract ?? (version.StartsWith(
            "local-",
            StringComparison.Ordinal
        ) ? ReadContract(version) : null);
    /// <summary>Looks up a callable workflow by its binding.</summary>
    public bool TryCallable(
        string key,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out CallableWorkflow? target
    )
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
    internal IEnumerable<CallableWorkflow> MatchingContracts(string version) =>
        callables.Values.Where(c => c.Version == version).Concat(
            ContractForVersion(version) is { } c ? [c] : []
        ).DistinctBy(c => c.Binding);
    private IEnumerable<CallableWorkflow> HistoricalContracts() =>
        CallableRevisions().Select(ContractForVersion).OfType<CallableWorkflow>();
    private IEnumerable<CallableWorkflow> ActiveContracts() =>
        Active.Values.Select(ContractForVersion).OfType<CallableWorkflow>()
            .Concat(
                ShowExamples ? BuiltinDefinitions.Values.Select(
                v => v.Contract
            ).OfType<CallableWorkflow>() : []
            ).DistinctBy(c => c.Binding);
    private readonly ConcurrentDictionary<string, CallableWorkflow> callables = new(
        StringComparer.Ordinal
    );
    /// <summary>Validates and registers a workflow as a callable resource and tool.</summary>
    public void RegisterCallable(CallableWorkflow item)
    {
        EnsureConfigurable();
        item = CatalogContracts.Pin(item, Types);
        ValidateCallable(item);
        if (!callables.TryAdd(
            item.Binding,
            item
        ))
            throw new InvalidDataException("duplicate_callable");
        AddResource(
            new Resource(
            "workflow",
            item.Name,
            1,
            item.Revision,
            item.Description
        )
            { Capabilities = item }
        );
        RegisterTool(item.Binding);
    }

    internal void ValidateCallable(CallableWorkflow item)
    {
        CatalogContracts.Validate(item);
        if (callables.TryGetValue(
            item.Binding,
            out CallableWorkflow? configured
        ) && configured.Revision != item.Revision)
            throw new InvalidDataException("callable_conflict");
    }

    internal bool Available(CallableWorkflow item)
    {
        if (ShowExamples && Builtins.GetValueOrDefault(item.Workflow) == item.Version)
            return true;
        if (!Active.TryGetValue(
            item.Workflow,
            out string? active
        ) || !IsPublished(
            item.Workflow,
            item.Version
        ) ||
            Revision(item.Version)?.Id != item.Workflow)
            return false;
        return ContractForVersion(item.Version)?.Binding != item.Binding || DesignFor(
            active
        )?.Callable != null;
    }

    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; private set; } = new();

    /// <summary>Gets the fingerprint of the sealed host capability policy.</summary>
    public string PolicyRevision { get; private set; } = "";
    internal string RunPolicyRevision { get; private set; } = "";
    private string? policyEndpoint;
    internal string RevisionWith(IEnumerable<Resource> execution) =>
        CatalogContracts.Revision(
            Access.StaticResources.Where(r => r.Type != "provider").Concat(execution),
            policyEndpoint,
            Limits
        );

    internal void PublishEnvironments(ExecutionResources next, string revision)
    {
        Access.Execution = next;
        RunPolicyRevision = revision;
        PolicyRevision = CatalogContracts.Revision(Resources, policyEndpoint, Limits);
    }

    internal void SealPolicy(string? endpoint, ExecutionLimits limits)
    {
        sealedPolicy = true;
        policyEndpoint = endpoint;
        Limits = limits;
        PolicyRevision = CatalogContracts.Revision(Resources, endpoint, limits);
        RunPolicyRevision = RevisionWith(Access.Execution.Entries.Values);
    }

    internal Resource? ToolResource(string key) =>
        Access.Find("tool", key);

    internal string? ToolRevision(string key) =>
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
                $"Resource registration failed: {resource.Type}/{resource.Id}"
            );
    }

    /// <summary>Gets the resources and available callable workflows visible to an owner.</summary>
    public IEnumerable<Resource> Discover(string owner) => Resources.Where(
        r => r.Capabilities is not CallableWorkflow callable || Available(callable)
    ).Concat(
        ActiveContracts()
        .Where(
            c => (Active.GetValueOrDefault(
            c.Workflow
        ) ?? (ShowExamples ? Builtins.GetValueOrDefault(
            c.Workflow
        ) : null)) == c.Version && Available(c)
        )
        .Select(
            c => new Resource(
            "workflow",
            c.Name,
            1,
            c.Revision,
            c.Description
        )
            { Capabilities = c }
        )
    ).Where(
            r => Permits(
            owner,
            r.Type + "/" + r.Id
        )
        )
        .OrderByDescending(r => r.Type == "skill");

    internal readonly ConcurrentDictionary<string, string> Active = new();
    internal IReadOnlyDictionary<string, string> Builtins => definitions;
    internal bool ShowExamples { get; set; } = true;
    /// <summary>Returns whether a built-in workflow alias is registered.</summary>
    public bool Supports(string name) => definitions.ContainsKey(name);
    /// <summary>Gets the currently visible workflow names.</summary>
    public IReadOnlyCollection<string> Names => Active.Keys.Concat(
        ShowExamples ? definitions.Keys : []
    ).Distinct().Order().ToArray();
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

internal sealed record ExecutionResources(
    Dictionary<(string Type, string Id), Resource> Entries,
    Dictionary<string, IRegisteredTool> Tools,
    HashSet<string> Grants
)
{
    internal IRegisteredTool? ResolveTool(IEnumerable<IRegisteredTool> tools, string binding) =>
        Tools.GetValueOrDefault(binding)
            ?? tools.SingleOrDefault(tool => tool.Binding == binding);

    internal HashSet<string> Restricted { get; } =
        Entries.Keys.Select(k => k.Type + "/" + k.Id).ToHashSet();
}

internal sealed class CatalogResources
{
    private volatile Dictionary<(string Type, string Id), Resource> entries = [];
    internal IProviderLifecycle? Providers { get; set; }
    internal IBrainCommands? BrainCommands { get; set; }
    internal volatile ExecutionResources Execution = new([], [], []);
    internal Action<Action<ExecutionResources>>? RefreshEnvironments { get; set; }
    internal IEnumerable<Resource> StaticResources => entries.Values;
    internal IEnumerable<Resource> Registered => entries.Values.Concat(Execution.Entries.Values);
    internal Resource? Find(string type, string id) =>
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

    internal void ReplaceProviders(IEnumerable<Resource> providers)
    {
        var next = entries.Where(pair => pair.Key.Type != "provider").ToDictionary();
        foreach (Resource provider in providers)
            next.Add(("provider", provider.Id), provider);
        entries = next;
    }

    internal string? Owner { get; private set; }
    private HashSet<string>? resources;

    internal void Configure(string owner, IReadOnlySet<string>? grants)
    {
        Owner = owner;
        resources = grants?.ToHashSet(StringComparer.Ordinal);
    }

    internal IReadOnlySet<string>? For(string owner) =>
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

internal static class CatalogContracts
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
                    }
                ),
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
                    "Missing input contract."
                ),
                Outcomes = item.Outcomes == null ? null : WorkflowOutcome.Pin(
                    item.Outcomes,
                    definitions
                )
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
            c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'
        ))
            return false;
        return !string.IsNullOrWhiteSpace(item.Description) && item.Description.Length <= 512;
    }

    private static bool ValidGrants(CallableWorkflow item) =>
        item.Grants is { Length: <= 128 } && !item.Grants.Any(
            g => string.IsNullOrEmpty(g) || !g.Contains('/') || g.Length > 192
        );

    internal static string Revision(
        IEnumerable<Resource> resources,
        string? endpoint,
        ExecutionLimits limits
    )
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
            row.Kind
        )?.Configuration?.FirstOrDefault(
            f => f.ResourceType == "tool"
        );
        if (field == null || row.Configuration?.GetValueOrDefault(
            field.Name
        ) is not { ValueKind: JsonValueKind.String } value)
            return null;
        string key = value.GetString()!;
        return catalog.ToolResource(key)?.Capabilities as ToolDescriptor;
    }

    internal static PinnedToolContract? PinTool(this Catalog catalog, WorkflowRow row)
    {
        if (catalog.SelectedTool(row) is not { } descriptor)
            return null;
        ActivityField field = catalog.Activities[row.Kind].Configuration!.Single(
            f => f.ResourceType == "tool"
        );
        string key = row.Configuration![field.Name].GetString()!;
        string revision = catalog.ToolRevision(key)!;
        return new(
            key,
            revision,
            descriptor.InputSchema,
            descriptor.OutputSchema,
            descriptor.Implementation == "mxc"
        );
    }
}
