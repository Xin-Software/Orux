using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed class BrainApi(
    ICommandBus commands,
    IQueryBus queries,
    Catalog catalog,
    BrainInbox inbox,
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
                _ = commands.Send<ChangeProfileCommand, int>(
                    new ChangeProfileCommand(BrainFields.Required(data, "profile", 16))).Value;
                break;
            case "brain/permit":
                Fields.Object(data, "workflow", "version", "environment", "enabled", "expiresAt");
                return commands.Send<PermitTaskCommand, object>(new PermitTaskCommand(data)).Value;
            case "brain/permits":
                Fields.Object(data, "offset");
                return queries.Get<PermittedTasksQuery, object>(
                    new PermittedTasksQuery(Fields.Number(data, "offset", 0))).Value;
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
                return commands.Send<BindProceduresCommand, object>(
                    new BindProceduresCommand(
                        BrainFields.Required(data, "version", 100),
                        Fields.Text(data, "grantId", 128))).Value;
            case "brain/activate":
                Fields.Object(data, "workflow", "version");
                _ = commands.Send<ActivateBrainCommand, int>(
                    new ActivateBrainCommand(
                        BrainFields.Required(data, "workflow", 64),
                        BrainFields.Required(data, "version", 100))).Value;
                break;
            case "brain/disable":
                Fields.Object(data);
                _ = commands.Send<DisableBrainCommand, int>(new DisableBrainCommand()).Value;
                break;
            case "brain/restore":
                Fields.Object(data, "target");
                _ = commands.Send<RestoreBrainCommand, int>(
                    new RestoreBrainCommand(BrainFields.Required(data, "target", 16))).Value;
                break;
            case "brain/send":
                return Present(Send(data, grant), grant);
            case "brain/history":
                return History(data, grant);
            default:
                return await discoveryRequests.DiscoveryManagement(method, data);
        }
        return queries.Get<BrainStatusQuery, object>(new BrainStatusQuery()).Value;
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
        return queries.Get<BrainHistoryQuery, BrainReceipt[]>(
            new BrainHistoryQuery(Prefix(grant) + thread, key)).Value.Select(
                r => Present(r, grant));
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
