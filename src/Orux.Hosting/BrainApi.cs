using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed class BrainApi(
    Catalog catalog,
    BrainConfiguration configuration,
    DelegatedTasks delegatedTasks,
    BrainInbox inbox,
    ProcedureCommands authority,
    BrainProfiles profiles,
    BrainLibrary templates,
    DiscoveryRequests discoveryRequests)
{
    internal async Task<object> Request(string method, JsonElement data, string? grant)
    {
        if (!catalog.Activities.ContainsKey("Managed Agent"))
            throw new ApiError(409, "brain_requires_ai");
        switch (method)
        {
            case "brain/profiles":
                Fields.Object(data);
                return profiles.Profiles();
            case "brain/profile":
                Fields.Object(data, "profile");
                configuration.ChangeProfile(BrainFields.Required(data, "profile", 16));
                break;
            case "brain/permit":
                Fields.Object(data, "workflow", "version", "environment", "enabled", "expiresAt");
                return delegatedTasks.PermitTask(data);
            case "brain/permits":
                Fields.Object(data, "offset");
                return delegatedTasks.PermittedTasks(Fields.Number(data, "offset", 0));
            case "brain/status":
                Fields.Object(data);
                break;
            case "brain/setup":
                await templates.Setup(data);
                break;
            case "brain/template":
                return await templates.PreviewTemplate(data);
            case "brain/authority":
                Fields.Object(data, "version", "grantId");
                return authority.BindProcedures(
                    BrainFields.Required(data, "version", 100),
                    Fields.Text(data, "grantId", 128));
            case "brain/activate":
                Fields.Object(data, "workflow", "version");
                configuration.ActivateBrain(
                    BrainFields.Required(data, "workflow", 64),
                    BrainFields.Required(data, "version", 100));
                break;
            case "brain/disable":
                Fields.Object(data);
                configuration.DisableBrain();
                break;
            case "brain/restore":
                Fields.Object(data, "target");
                configuration.RestoreBrain(BrainFields.Required(data, "target", 16));
                break;
            case "brain/send":
                return Present(Send(data, grant), grant);
            case "brain/history":
                return History(data, grant);
            default:
                return await discoveryRequests.DiscoveryManagement(method, data);
        }
        return configuration.BrainStatus();
    }

    // A space is outside Fields.Key, so external IDs cannot forge the internal namespace.
    private IEnumerable<BrainReceipt> History(JsonElement data, string? grant)
    {
        Fields.Object(data, "conversationId", "grantId", "eventId");
        if (data.TryGetProperty("grantId", out _))
        {
            if (grant != null)
                throw new ApiError(403, "forbidden");
            grant = Fields.Key(BrainFields.Required(data, "grantId", 64));
        }
        string thread = Fields.Key(BrainFields.Required(data, "conversationId", 128));
        string? id = Fields.Text(data, "eventId", 128);
        string? key = id == null ? null : Prefix(grant) + Fields.Key(id);
        return inbox.BrainHistory(Prefix(grant) + thread, key).Select(r => Present(r, grant));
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
        return inbox.ReceiveBrainMessage(
            new(
                Prefix(grant) + Fields.Key(BrainFields.Required(data, "eventId", 128)),
                Prefix(grant) + Fields.Key(BrainFields.Required(data, "conversationId", 128)),
                BrainFields.Required(data, "text", remember ? 2048 : 8192),
                remember),
            grant);
    }
}
