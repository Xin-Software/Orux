using Orux.Application;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

namespace Orux.Hosting;

internal sealed class DiscoveryRequests(
    ICommandBus commands,
    IQueryBus queries,
    BudgetPolicy budget,
    DiscoveryCycle discovery,
    BrainLibrary templates,
    ContextRequests contextRequests)
{
    internal async Task<object> DiscoveryManagement(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/sources":
                Fields.Object(data);
                return queries.Get<ReferencesQuery, object>(new ReferencesQuery()).Value;
            case "brain/source":
                Fields.Object(data, "id", "revision", "enabled");
                if (!data.TryGetProperty("enabled", out JsonElement enabled)
                    || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_reference");
                return commands.Send<ApproveReferenceCommand, object>(
                    new ApproveReferenceCommand(
                        Fields.Key(BrainFields.Required(data, "id", 128)),
                        Fields.Number(data, "revision", 0),
                        enabled.GetBoolean())).Value;
            case "brain/discovery":
                Fields.Object(data, "offset");
                return queries.Get<DiscoveryStatusQuery, object>(
                    new DiscoveryStatusQuery(Fields.Number(data, "offset", 0))).Value;
            case "brain/discovery-install":
                return await templates.InstallDiscovery(data);
            case "brain/discovery-activate":
                Fields.Object(data, "workflow", "version", "hourly");
                return discovery.InstallDiscovery(
                    BrainFields.Required(data, "workflow", 64),
                    BrainFields.Required(data, "version", 100),
                    Fields.Number(data, "hourly", -1));
            case "brain/discovery-control":
                Fields.Object(data, "action", "id", "hourly");
                return discovery.ControlDiscovery(
                    BrainFields.Required(data, "action", 16),
                    Fields.Text(data, "id", 64),
                    Fields.Number(data, "hourly", -1));
            case "brain/budget":
                Fields.Object(data);
                return budget.WeeklyUsage();
            case "brain/charges":
                Fields.Object(data, "cursor");
                return queries.Get<ChargesQuery, object>(
                    new ChargesQuery(Fields.Text(data, "cursor", 64))).Value;
            case "brain/verify-usage":
                Fields.Object(data, "attempt", "input", "output");
                return budget.VerifyUsage(
                    BrainFields.Required(data, "attempt", 64),
                    Fields.Number(data, "input", -1),
                    Fields.Number(data, "output", -1));
            case "brain/resources":
                return queries.Get<BrainResourcesQuery, object>(
                    new BrainResourcesQuery(data)).Value;
            default:
                return contextRequests.Contexts(method, data);
        }
    }
}
