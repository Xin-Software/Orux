using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;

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
        SqliteDatabase db = ctx.RequestServices.GetRequiredService<SqliteDatabase>();
        if (db.Access.AuthenticateGrant(header[7..]) is not { } id)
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
            db.Access.CheckGrant(id, operation, resource);
        return true;
    }

    // Never write raw method names or rejected resource values into the audit log.
    internal static void Denied(HttpContext ctx, SqliteDatabase db, string method)
    {
        if (Id(ctx) is { } id)
            db.Access.RecordDenial(id, Targets.ContainsKey(method) ? method : "restricted");
    }

    internal static void Authorize(HttpContext ctx, SqliteDatabase db, string method, JsonElement p)
    {
        if (Id(ctx) is not { } id)
            return;
        if (!db.Access.GrantCurrent(id))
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
        db.Access.CheckGrant(id, method, resource);
    }

    internal static Submission SubmissionFor(
        HttpContext ctx,
        JsonElement data,
        string? key,
        string? fallback,
        IRunAdmission db)
    {
        if (Id(ctx) is not { } id)
            return Submission.Parse(data, key, fallback, db, Protocol.Owner);
        if (data.TryGetProperty("sessionId", out _) || Fields.Text(data, "workflow", 128) == null)
            throw new ApiError(403, "forbidden");
        string version = Fields.Text(data, "workflowVersion", 128)
            ?? throw new ApiError(403, "forbidden");
        if (!ctx.WebSockets.IsWebSocketRequest)
            ctx.RequestServices.GetRequiredService<SqliteDatabase>().Access.CheckGrant(id, "run/submit", version);
        return Submission.ParseForGrant(data, key, db, Protocol.Owner, id);
    }

    internal static object Manage(HttpContext ctx, SqliteDatabase db, string method, JsonElement p)
    {
        string? caller = Id(ctx);
        switch (method)
        {
            case "token/current" or "token/list":
                Fields.Object(p);
                return db.Access.ManageGrant(caller, method, null);
            case "token/inspect" or "token/revoke":
                Fields.Object(p, "id");
                return db.Access.ManageGrant(caller, method, Fields.Text(p, "id", 64));
            case "token/create":
                return db.Access.CreateGrant(caller, Parse(p, caller));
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
