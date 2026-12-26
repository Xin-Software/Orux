using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class DiscoveryRequests(
    BudgetQueries budget,
    DiscoveryCommands discovery,
    ReferenceCommands references,
    ResourceQueries usage,
    BrainLibrary templates,
    ContextRequests contextRequests)
{
    internal async Task<object> DiscoveryManagement(string method, JsonElement data)
    {
        switch (method)
        {
            case "brain/sources":
                Fields.Object(data);
                return references.References();
            case "brain/source":
                Fields.Object(data, "id", "revision", "enabled");
                if (!data.TryGetProperty("enabled", out JsonElement enabled)
                    || enabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new ApiError(422, "invalid_reference");
                return references.ApproveReference(
                    Fields.Key(BrainFields.Required(data, "id", 128)),
                    Fields.Number(data, "revision", 0),
                    enabled.GetBoolean());
            case "brain/discovery":
                Fields.Object(data, "offset");
                return discovery.DiscoveryStatus(Fields.Number(data, "offset", 0));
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
                return budget.Charges(Fields.Text(data, "cursor", 64));
            case "brain/verify-usage":
                Fields.Object(data, "attempt", "input", "output");
                return budget.VerifyUsage(
                    BrainFields.Required(data, "attempt", 64),
                    Fields.Number(data, "input", -1),
                    Fields.Number(data, "output", -1));
            case "brain/resources":
                return usage.BrainResources(data);
            default:
                return contextRequests.Contexts(method, data);
        }
    }
}
