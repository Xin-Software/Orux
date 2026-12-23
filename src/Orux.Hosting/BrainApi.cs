using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed partial class BrainApi(RunStore store, WorkflowLibrary library)
{
    internal async Task<object> Request(string method, JsonElement data, string? grant)
    {
        if (!store.Catalog.Activities.ContainsKey("Managed Agent"))
            throw new ApiError(409, "brain_requires_ai");
        switch (method)
        {
            case "brain/profiles":
                Fields.Object(data);
                return store.Profiles();
            case "brain/profile":
                Fields.Object(data, "profile");
                store.ChangeProfile(Required(data, "profile", 16));
                break;
            case "brain/permit":
                Fields.Object(data, "workflow", "version", "environment", "enabled", "expiresAt");
                return store.PermitTask(data);
            case "brain/permits":
                Fields.Object(data, "offset");
                return store.PermittedTasks(Fields.Number(data, "offset", 0));
            case "brain/status":
                Fields.Object(data);
                break;
            case "brain/setup":
                await Setup(data);
                break;
            case "brain/template":
                return await PreviewTemplate(data);
            case "brain/authority":
                Fields.Object(data, "version", "grantId");
                return store.BindProcedures(
                    Required(data, "version", 100),
                    Fields.Text(data, "grantId", 128)
                );
            case "brain/activate":
                Fields.Object(data, "workflow", "version");
                store.ActivateBrain(Required(data, "workflow", 64), Required(data, "version", 100));
                break;
            case "brain/disable":
                Fields.Object(data);
                store.DisableBrain();
                break;
            case "brain/restore":
                Fields.Object(data, "target");
                store.RestoreBrain(Required(data, "target", 16));
                break;
            case "brain/send":
                return Present(Send(data, grant), grant);
            case "brain/history":
                return History(data, grant);
            default:
                return await DiscoveryManagement(method, data);
        }
        return store.BrainStatus();
    }

    private async Task<object> DiscoveryManagement(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/sources":
                Fields.Object(data);
                return store.References();
            case "brain/source":
                Fields.Object(data, "id", "revision", "enabled");
                if (!data.TryGetProperty("enabled", out JsonElement enabled)
                    || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_reference");
                return store.ApproveReference(
                    Fields.Key(Required(data, "id", 128)),
                    Fields.Number(data, "revision", 0),
                    enabled.GetBoolean()
                );
            case "brain/discovery":
                Fields.Object(data, "offset");
                return store.DiscoveryStatus(Fields.Number(data, "offset", 0));
            case "brain/discovery-install":
                return await InstallDiscovery(data);
            case "brain/discovery-activate":
                Fields.Object(data, "workflow", "version", "hourly");
                return store.InstallDiscovery(
                    Required(data, "workflow", 64),
                    Required(data, "version", 100),
                    Fields.Number(data, "hourly", -1)
                );
            case "brain/discovery-control":
                Fields.Object(data, "action", "id", "hourly");
                return store.ControlDiscovery(
                    Required(data, "action", 16),
                    Fields.Text(data, "id", 64),
                    Fields.Number(data, "hourly", -1)
                );
            case "brain/budget":
                Fields.Object(data);
                return store.WeeklyUsage();
            case "brain/charges":
                Fields.Object(data, "cursor");
                return store.Charges(Fields.Text(data, "cursor", 64));
            case "brain/verify-usage":
                Fields.Object(data, "attempt", "input", "output");
                return store.VerifyUsage(
                    Required(data, "attempt", 64),
                    Fields.Number(data, "input", -1),
                    Fields.Number(data, "output", -1)
                );
            case "brain/resources":
                return store.BrainResources(data);
            default:
                return Contexts(method, data);
        }
    }

    private object Contexts(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/relationship-history":
                Fields.Object(data, "newer", "older", "before");
                return store.RelationshipHistory(
                    Fields.Key(Required(data, "newer", 128)),
                    Fields.Key(Required(data, "older", 128)),
                    Fields.Number(data, "before", long.MaxValue)
                );
            case "brain/associate":
                Fields.Object(data, "newer", "older", "kind", "active");
                if (!data.TryGetProperty("active", out JsonElement active)
                    || active.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_relationship");
                return store.Associate(
                    Fields.Key(Required(data, "newer", 128)),
                    Fields.Key(Required(data, "older", 128)),
                    Required(data, "kind", 32),
                    active.GetBoolean()
                );
            case "brain/contexts":
                Fields.Object(data, "offset", "limit");
                return store.WorkingContexts(
                    Fields.Number(data, "offset", 0),
                    Fields.Number(data, "limit", 64)
                );
            case "brain/limits":
                Fields.Object(data, "contexts", "detailBytes");
                return store.LimitAttention(
                    Fields.Number(data, "contexts", -1),
                    Fields.Number(data, "detailBytes", -1)
                );
            case "brain/focus":
                Fields.Object(data, "conversationId", "contextId", "objective");
                return store.FocusConversation(
                    Fields.Key(Required(data, "conversationId", 128)),
                    Fields.Key(Required(data, "contextId", 128)),
                    Required(data, "objective", 256)
                );
            case "brain/context-history":
                Fields.Object(data, "contextId", "after", "archive");
                return store.ContextHistory(
                    Fields.Key(Required(data, "contextId", 128)),
                    Fields.Number(data, "after", 0),
                    IncludeArchive(data)
                );
            case "brain/replace":
                return ReplaceContext(data);
            case "brain/compact":
                Fields.Object(data, "contextId", "expectedRevision");
                return store.CompactFocus(
                    Fields.Key(Required(data, "contextId", 128)),
                    Fields.Number(data, "expectedRevision", -1)
                );
            default:
                return Coordination(method, data);
        }
    }

    private static bool IncludeArchive(JsonElement data)
    {
        if (!data.TryGetProperty("archive", out JsonElement flag))
            return false;
        if (flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_archive");
        return flag.GetBoolean();
    }

    private object ReplaceContext(JsonElement data)
    {
        Fields.Object(data, "contextId", "expectedRevision", "level", "summary", "events");
        if (!data.TryGetProperty("events", out JsonElement events)
            || events.ValueKind != JsonValueKind.Array || events.GetArrayLength() > 32
            || events.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
            throw new ApiError(422, "invalid_checkpoint");
        return store.ReviewFocus(
            new(
                Fields.Key(Required(data, "contextId", 128)),
                Fields.Number(data, "expectedRevision", -1),
                Required(data, "level", 16),
                Fields.Text(data, "summary", 4096) ?? throw new ApiError(422, "invalid_summary"),
                events.EnumerateArray().Select(e => e.GetString()!).ToArray()
            )
        );
    }

    private object Coordination(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/consolidate":
                Fields.Object(data, "topic", "events");
                return store.Consolidate(BeliefTopic(data), data);
            case "brain/review-belief":
                Fields.Object(data, "topic", "id", "decision");
                return store.ReviewBelief(
                    BeliefTopic(data),
                    Fields.Key(Required(data, "id", 32)),
                    Required(data, "decision", 16)
                );
            case "brain/beliefs":
                Fields.Object(data, "topic", "offset");
                return store.Beliefs(BeliefTopic(data), Fields.Number(data, "offset", 0));
            case "brain/reconcile":
                Fields.Object(data, "runId");
                return store.SubscribeWorkflow(Fields.Key(Required(data, "runId", 128)), null);
            case "brain/subscribe":
                Fields.Object(data, "runId", "conversationId");
                return store.SubscribeWorkflow(
                    Fields.Key(Required(data, "runId", 128)),
                    Fields.Key(Required(data, "conversationId", 128))
                );
            case "brain/subscriptions":
                Fields.Object(data, "conversationId");
                return store.WorkflowSubscriptions(
                    Fields.Key(Required(data, "conversationId", 128))
                );
            case "brain/promises":
                Fields.Object(data, "id", "offset");
                return store.Promises(
                    Fields.Text(data, "id", 128),
                    Fields.Number(data, "offset", 0)
                );
            case "brain/promise":
                Fields.Object(data, "id", "promise", "sourceEventId");
                if (!data.TryGetProperty("promise", out JsonElement proposal))
                    throw new ApiError(422, "invalid_promise");
                return store.RecordPromise(
                    PromiseId(data),
                    BrainPromise.Read(proposal),
                    Fields.Text(data, "sourceEventId", 128)
                );
            case "brain/evaluate":
                Fields.Object(data, "id", "outcome");
                return store.EvaluatePromise(PromiseId(data), Required(data, "outcome", 16));
            case "brain/release":
                Fields.Object(data, "id");
                return store.ReleasePromise(PromiseId(data));
            default:
                throw new ApiError(404, "method_not_found");
        }
    }

    private static string BeliefTopic(JsonElement data) =>
        Fields.Key(Required(data, "topic", 64)).ToLowerInvariant();

    private static string PromiseId(JsonElement data) => Fields.Key(Required(data, "id", 128));

    private static string Required(JsonElement data, string field, int length)
    {
        string? text = Fields.Text(data, field, length);
        if (string.IsNullOrWhiteSpace(text) || text.Contains('\0'))
            throw new ApiError(422, "invalid_" + field);
        return text;
    }

    // A space is outside Fields.Key, so external IDs cannot forge the internal namespace.
    private IEnumerable<BrainReceipt> History(JsonElement data, string? grant)
    {
        Fields.Object(data, "conversationId", "grantId", "eventId");
        if (data.TryGetProperty("grantId", out _))
        {
            if (grant != null)
                throw new ApiError(403, "forbidden");
            grant = Fields.Key(Required(data, "grantId", 64));
        }
        string thread = Fields.Key(Required(data, "conversationId", 128));
        string? id = Fields.Text(data, "eventId", 128);
        string? key = id == null ? null : Prefix(grant) + Fields.Key(id);
        return store.BrainHistory(Prefix(grant) + thread, key).Select(r => Present(r, grant));
    }

    private static string Prefix(string? grant) => grant == null ? "" : $"@{grant} ";

    private static BrainReceipt Present(BrainReceipt receipt, string? grant)
    {
        int offset = Prefix(grant).Length;
        return receipt with
        {
            EventId = receipt.EventId[offset..],
            ConversationId = receipt.ConversationId[offset..],
        };
    }

    private BrainReceipt Send(JsonElement data, string? grant)
    {
        Fields.Object(data, "conversationId", "eventId", "text", "remember");
        bool remember = false;
        if (data.TryGetProperty("remember", out JsonElement save))
        {
            if (save.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new ApiError(422, "invalid_remember");
            remember = save.GetBoolean();
        }
        return store.ReceiveBrainMessage(
            new(
                Prefix(grant) + Fields.Key(Required(data, "eventId", 128)),
                Prefix(grant) + Fields.Key(Required(data, "conversationId", 128)),
                Required(data, "text", remember ? 2048 : 8192),
                remember
            ),
            grant
        );
    }

    private int installing;

    private async Task Setup(JsonElement data)
    {
        if (Interlocked.Exchange(ref installing, 1) != 0)
            throw new ApiError(409, "brain_setup_in_progress");
        try
        {
            await Install(data);
        }
        finally
        {
            Interlocked.Exchange(ref installing, 0);
        }
    }

    private async Task Install(JsonElement data)
    {
        Fields.Object(
            data,
            "identity",
            "instructions",
            "model",
            "provider",
            "historyLimit",
            "recallLimit",
            "profile",
            "discovery",
            "template"
        );
        string profile = Fields.Text(data, "profile", 16) ?? "none";
        store.RequireProfile(profile);
        long history = Fields.Number(data, "historyLimit", 6);
        long recall = Fields.Number(data, "recallLimit", 3);
        if (history > int.MaxValue || recall > 8)
            throw new ApiError(422, "invalid_brain_limits");
        var settings = new BrainSettings(
            Required(data, "identity", 96),
            Required(data, "instructions", 2048),
            Required(data, "model", 256),
            Fields.Text(data, "provider", 128),
            (int)history,
            (int)recall
        );
        store.Catalog.Secrets.Reject(data.GetRawText());
        const string id = "orux-brain";
        foreach (string? field in new[]
        {
            settings.Identity, settings.Instructions, settings.Model, settings.Provider,
        })
            if (field != null)
                store.Catalog.Secrets.Reject(field);
        if (store.BrainInstalled())
            throw new ApiError(409, "brain_already_configured");
        string? template = Fields.Text(data, "template", 16);
        bool learn = SetupDiscovery(data);
        if (learn && template == "sequential")
            throw new ApiError(422, "invalid_template");
        JsonElement design = template switch
        {
            null or "callable" => await Template(settings, true),
            "sequential" => JsonSerializer.SerializeToElement(
                ReadDesign("SequentialBrain", settings),
                WorkflowDesign.Json
            ),
            _ => throw new ApiError(422, "invalid_template"),
        };
        (string Workflow, string Version)? discovery = learn ? await PrepareDiscovery(settings)
            : null;
        string version = await PublishCoordinator(id, design);
        store.ConfigureBrain(settings, id, version, profile, discovery);
    }

    private static bool SetupDiscovery(JsonElement data)
    {
        if (!data.TryGetProperty("discovery", out JsonElement enabled))
            return false;
        if (enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, "invalid_discovery");
        return enabled.GetBoolean();
    }

    private async Task<string> PublishCoordinator(string id, JsonElement design)
    {
        JsonElement request = JsonSerializer.SerializeToElement(
            new { id, dataVersion = 2, design }
        );
        WorkflowDraft draft = store.ReserveBrainSetup(id, design)
            ?? (WorkflowDraft)await library.Manage("save", request, Protocol.Owner);
        if (draft.Basis is { } version)
            return version;
        JsonElement publish = JsonSerializer.SerializeToElement(
            new { id, revision = draft.Revision }
        );
        WorkflowDraft published;
        try
        {
            published = (WorkflowDraft)await library.Manage("publish", publish, Protocol.Owner);
        }
        catch (ApiError)
        {
            await library.Manage("discard", publish, Protocol.Owner);
            throw;
        }
        return published.Basis!;
    }
}
