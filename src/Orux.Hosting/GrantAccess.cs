using Orux.Application.Runs;
using Xin.Libs.Results;
using Orux.Application;
using System.Text.Json;

namespace Orux.Hosting;

internal static class GrantAccess
{
    private static readonly object Key = new();

    internal static string? Id(HttpContext ctx) => ctx.Items[Key] as string;

    internal static bool Authenticate(HttpContext ctx)
    {
        string header = ctx.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            || !BearerToken.Valid(header[7..]))
            return false;

        IQueryBus queries = ctx.RequestServices.GetRequiredService<IQueryBus>();
        if (queries.Get<AuthenticateGrantQuery, string?>(
                new AuthenticateGrantQuery(header[7..])).Require() is not { } id)
            return false;
        ctx.Items[Key] = id;
        string? route = (ctx.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        string? resource = ctx.Request.RouteValues["id"] as string;
        string? operation = (ctx.Request.Method, route) switch
        {
            ("GET", "/v1/ws") or ("POST", "/v1/runs") => null,
            ("GET", "/v1/runs/{id}") => "run/get",
            ("POST", "/v1/runs/{id}/cancel") => "run/cancel",
            ("GET", "/v1/runs/{id}/usage") => "usage/get",
            ("GET", "/v1/sessions/{id}") => "session/get",
            _ => throw new ApiError(403, "forbidden"),
        };
        if (operation != null)
            _ = ctx.RequestServices.GetRequiredService<ICommandBus>().Send<CheckGrantCommand, Unit>(
                new CheckGrantCommand(id, operation, resource)).Require();
        return true;
    }

    // Never write raw method names or rejected resource values into the audit log.
    internal static void Denied(HttpContext ctx, ICommandBus commands, string method)
    {
        if (Id(ctx) is { } id)
            _ = commands.Send<RecordDenialCommand, Unit>(
                    new RecordDenialCommand(
                        id,
                        Targets.ContainsKey(method) ? method : "restricted")).Require();
    }

    internal static void Authorize(
        HttpContext ctx,
        ICommandBus commands,
        IQueryBus queries,
        string method,
        JsonElement p)
    {
        if (Id(ctx) is not { } id)
            return;
        if (!queries.Get<GrantCurrentQuery, bool>(
            new GrantCurrentQuery(id)).Require())
            throw new ApiError(401, "unauthorized");
        if (method.StartsWith("token/", StringComparison.Ordinal))
            return;
        string? resource = null;
        if (method != "initialize")
        {
            if (!Targets.TryGetValue(method, out string? target))
                throw new ApiError(403, "forbidden");
            resource = Fields.Text(p, target, 128);
        }
        if (method == "brain/send" && p.TryGetProperty("remember", out JsonElement remember)
            && remember.ValueKind != JsonValueKind.False)
            throw new ApiError(403, "forbidden");
        _ = commands.Send<CheckGrantCommand, Unit>(
            new CheckGrantCommand(id, method, resource)).Require();
    }

    internal static Submission SubmissionFor(
        HttpContext ctx,
        JsonElement data,
        string? key,
        string? fallback,
        IQueryBus queries,
        Catalog catalog)
    {
        if (Id(ctx) is not { } id)
            return Submission.Parse(data, key, fallback, queries, catalog, Protocol.Owner);
        if (data.TryGetProperty("sessionId", out _) || Fields.Text(data, "workflow", 128) == null)
            throw new ApiError(403, "forbidden");
        string version = Fields.Text(data, "workflowVersion", 128)
            ?? throw new ApiError(403, "forbidden");
        if (!ctx.WebSockets.IsWebSocketRequest)
            _ = ctx.RequestServices.GetRequiredService<ICommandBus>().Send<CheckGrantCommand, Unit>(
                new CheckGrantCommand(id, "run/submit", version)).Require();
        return Submission.ParseForGrant(data, key, queries, catalog, Protocol.Owner, id);
    }

    internal static object Manage(
        HttpContext ctx,
        ICommandBus commands,
        string method,
        JsonElement p)
    {
        string? caller = Id(ctx);
        switch (method)
        {
            case "token/current":
                Fields.Object(p);
                return commands.Send<CurrentGrantCommand, object>(
                    new CurrentGrantCommand(caller)).Require();
            case "token/list":
                Fields.Object(p);
                return commands.Send<ListGrantsCommand, List<Grant>>(
                    new ListGrantsCommand(caller)).Require();
            case "token/inspect":
                Fields.Object(p, "id");
                return commands.Send<InspectGrantCommand, Grant>(
                    new InspectGrantCommand(caller, Fields.Text(p, "id", 64))).Require();
            case "token/revoke":
                Fields.Object(p, "id");
                return commands.Send<RevokeGrantCommand, Grant>(
                    new RevokeGrantCommand(caller, Fields.Text(p, "id", 64))).Require();
            case "token/create":
                return commands.Send<CreateGrantCommand, object>(
                    new CreateGrantCommand(caller, Parse(p, caller))).Require();
            default:
                throw new ApiError(404, "unknown_token_method");
        }
    }

    private static Grant Parse(JsonElement p, string? caller)
    {
        Fields.Object(
            p,
            "expiresAt",
            "scopes",
            "canIssue",
            "brainVersion",
            "maxInputs",
            "command",
            "approveCustomBrain");
        if (!p.TryGetProperty("scopes", out JsonElement scopes)
            || scopes.ValueKind != JsonValueKind.Array || scopes.GetArrayLength() is < 1 or > 32)
            throw new ApiError(422, "invalid_scopes");
        GrantScope[] requested = scopes.EnumerateArray().Select(ParseScope).Distinct().ToArray();
        string? version = Fields.Text(p, "brainVersion", 128);
        long inputs = Fields.Number(p, "maxInputs", 0);
        bool submit = requested.Any(scope => scope.Operation is "brain/send" or "run/submit");
        if (submit != (inputs > 0) || inputs > 1000 ||
            requested.Any(scope => scope.Operation == "brain/send") != (version != null))
            throw new ApiError(422, "invalid_input_limits");
        var grant = new Grant(
            Guid.NewGuid().ToString("N"),
            null,
            Fields.Number(p, "expiresAt", 0),
            p.TryGetProperty("canIssue", out JsonElement issue) && issue.GetBoolean(),
            requested,
            version,
            (int)inputs,
            false,
            0);
        if (p.TryGetProperty("approveCustomBrain", out JsonElement approval))
        {
            if (approval.ValueKind != JsonValueKind.True || version == null || caller != null)
                throw new ApiError(403, "forbidden");
            grant = grant with { ApproveCustomBrain = true };
        }
        return p.TryGetProperty("command", out JsonElement command)
            ? BindCommand(grant, caller, command) : grant;
    }

    private static Grant BindCommand(Grant grant, string? caller, JsonElement command)
    {
        if (caller != null)
            throw new ApiError(403, "forbidden");
        Fields.Object(command, "workflowVersion", "environmentId");
        string? workflow = Fields.Text(command, "workflowVersion", 128);
        string? environment = Fields.Text(command, "environmentId", 128);
        if (string.IsNullOrWhiteSpace(workflow) || string.IsNullOrWhiteSpace(environment)
            || grant.CanIssue || grant.Scopes.Any(
                scope => scope.Operation is not ("run/get" or "usage/get" or "session/get")))
            throw new ApiError(422, "invalid_command_grant");
        return grant with { Command = new(workflow, environment) };
    }

    private static readonly Dictionary<string, string> Targets = new()
    {
        ["memory/search"] = "runId",
        ["environment/get"] = "environmentId",
        ["brain/subscriptions"] = "conversationId",
        ["workflow/manage/create"] = "id",
        ["workflow/manage/revise"] = "id",
        ["brain/reconcile"] = "runId",
        ["run/get"] = "runId",
        ["run/cancel"] = "runId",
        ["usage/get"] = "runId",
        ["session/get"] = "sessionId",
        ["brain/history"] = "conversationId",
        ["brain/send"] = "conversationId",
        ["run/submit"] = "workflowVersion",
    };

    private static GrantScope ParseScope(JsonElement scope)
    {
        Fields.Object(scope, "operation", "resource");
        string? operation = Fields.Text(scope, "operation", 32);
        string? resource = Fields.Text(scope, "resource", 128);
        if (operation == null || !Targets.ContainsKey(operation)
            || string.IsNullOrWhiteSpace(resource))
            throw new ApiError(422, "invalid_scope");
        return new(operation, resource);
    }
}
