using Orux.Application;
using Orux.Workflows;
using System.Text.Json;
using static Orux.Hosting.Protocol;
using static Orux.Hosting.RpcWire;

namespace Orux.Hosting;

internal static class CatalogRequests
{
    internal static object? TypeRequest(
        HttpContext ctx,
        Catalog catalog,
        string method,
        JsonElement p)
    {
        switch (method)
        {
            case "type/dependencies":
                Fields.Object(p, "id");
                string typeId = Id(p, "id");
                if (!WorkflowDesign.Identifier(typeId))
                    throw new ApiError(422, "invalid_type_id");
                return ctx
                    .RequestServices.GetRequiredService<TypeAdministration>()
                    .References(typeId);
            case "type/list":
                Fields.Object(p);
                return catalog.Types;
            case "type/register" or "type/validate" or "type/retire":
                return ctx
                    .RequestServices.GetRequiredService<TypeAdministration>()
                    .Manage(method[5..], p);
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    internal static async Task<object?> ManageWorkflow(
        HttpContext ctx,
        IQueryBus queries,
        string method,
        JsonElement p)
    {
        if (method == "workflow/manage/compare")
            return queries.Get<ComparePublicationQuery, PublicationComparison>(
                new ComparePublicationQuery(p)).Require();
        return await ctx.RequestServices.GetRequiredService<WorkflowLibrary>()
            .Manage(method[16..], p, Owner, GrantAccess.Id(ctx));
    }

    internal static async Task<object?> Handle(
        HttpContext ctx, SocketEndpoint endpoint, string method, JsonElement p)
    {
        switch (method)
        {
            case "workflow/default":
                Fields.Object(p, "workflow");
                return new
                {
                    workflow = endpoint.Commands.Send<SetDefaultCommand, string?>(
                        new(Owner, Fields.Text(p, "workflow", 128))).Require()
                };
            case "usage/get":
                return endpoint.Queries.Get<GetUsageQuery, Usage>(
                    new(
                        Owner,
                        Id(p, "runId"),
                        !p.TryGetProperty("inclusive", out JsonElement inclusive)
                            || RpcSession.Boolean(inclusive, "invalid_inclusive"))).Require();
            case "models/list":
                Fields.Object(p, "provider");
                return await DiscoverModels(ctx, endpoint.Catalog, Id(p, "provider"), false);
            case "environment/get":
                Fields.Object(p, "environmentId");
                string environment = Id(p, "environmentId");
                return endpoint.Catalog.Discover(Owner)
                    .SingleOrDefault(r => r.Type == "environment" && r.Id == environment)
                    ?? throw new ApiError(404, "unknown_environment");
            case "resource/list":
                return endpoint.Catalog.Discover(Owner);
            case "tool/list":
                return endpoint.Catalog.DiscoverTools(Owner);
            case "workflow/list":
                return Protocol.Workflows(endpoint.Catalog);
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }
}
