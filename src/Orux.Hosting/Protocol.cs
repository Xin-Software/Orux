using System.Net.WebSockets;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Tools;
using Orux.Workflows;
using static Orux.Hosting.Protocol;
using static Orux.Hosting.RpcWire;

namespace Orux.Hosting;

/// <summary>Implements operations shared by the HTTP and native WebSocket interfaces.</summary>
public static class Protocol
{
    /// <summary>Identifies this instance's ledger entries across token replacements.</summary>
    public const string Owner = "local";

    internal static string Id(JsonElement p, string name) =>
        Fields.Text(p, name, 64) ?? throw new ApiError(422, "missing_id");

    private static int PageLimit(JsonElement p)
    {
        long limit = Fields.Number(p, "limit", 50);
        if (limit is < 1 or > 100)
            throw new ApiError(422, "invalid_record_page");
        return (int)limit;
    }

    internal static object? ExecutionRecord(
        IExecutionRecords queries,
        BlockCommands blocks,
        string method,
        JsonElement p)
    {
        switch (method)
        {
            case "execution/list":
                return queries.Executions(
                    Owner,
                    Fields.Text(p, "after", 128),
                    PageLimit(p),
                    Fields.Text(p, "workflow", 128),
                    Fields.Text(p, "status", 32));
            case "execution/detail":
                return queries.Execution(Owner, Id(p, "executionId"));
            case "execution/occurrences":
                return queries.Occurrences(
                    Owner,
                    Id(p, "executionId"),
                    Fields.Text(p, "after", 128),
                    PageLimit(p));
            case "execution/occurrence":
                return queries.Occurrence(Owner, Id(p, "executionId"), Id(p, "occurrenceId"));
            case "execution/value-evidence":
                return queries.EvidenceValue(
                    Owner,
                    Id(p, "executionId"),
                    Id(p, "occurrenceId"),
                    Id(p, "direction"),
                    Id(p, "portId"));
            case "execution/models":
                return queries.ModelInvocations(
                    Owner,
                    Id(p, "executionId"),
                    Fields.Text(p, "after", 128),
                    PageLimit(p));
            case "execution/tool-evidence":
                return queries.ToolEvidence(Owner, Id(p, "executionId"), Id(p, "invocationId"));
            case "execution/expire-evidence":
                blocks.ExpireEvidence(Owner, Id(p, "executionId"));
                return new { expired = true };
            case "execution/tools":
                return queries.ToolInvocations(
                    Owner,
                    Id(p, "executionId"),
                    Fields.Text(p, "after", 128),
                    PageLimit(p));
            case "execution/model-evidence":
                return queries.ModelEvidence(
                    Owner,
                    Id(p, "executionId"),
                    Id(p, "invocationId"),
                    Id(p, "direction"));
            case "execution/children":
                return queries.ChildInvocations(
                    Owner,
                    Id(p, "executionId"),
                    Fields.Text(p, "after", 128),
                    PageLimit(p));
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    /// <summary>Lists workflow names, versions, and entry information.</summary>
    public static object Workflows(Catalog catalog) =>
        catalog
            .Builtins.Where(x => catalog.ShowExamples && !catalog.Active.ContainsKey(x.Key))
            .Concat(catalog.Active.ToArray())
            .Select(
                x => new
                {
                    name = x.Key,
                    version = x.Value,
                    entry = catalog.Entry(x.Value),
                })
            .ToArray();

    /// <summary>Describes the protocol version, supported features, and limits.</summary>
    public static object Capabilities(Catalog catalog) =>
        new
        {
            protocolVersion = 1,
            capacity = Capacity.Current,
            capacityCeilings = Capacity.Safety,
            inferenceBudget = new
            {
                catalog.Limits.Calls,
                catalog.Limits.CumulativeInput,
                catalog.Limits.CumulativeOutput,
                catalog.Limits.ReuseSettledReservations,
            },
            maxToolArgumentBytes = Capacity.ToolArgumentBytes,
            maxEvidenceBytes = Capacity.EvidenceBytes,
            contextStructure = ContextContract.Structure,
            workflows = Workflows(catalog),
            features = new[]
            {
                "shared-sessions",
                "operator-memory",
                "documents",
                "workflow-authoring",
                "durable-admission",
                "sessions",
                "execution-records",
                "sse",
                "confirmation",
                "choice",
                "structured-input",
                "annotations",
                "execution-topology",
                "model-evidence",
                "tool-artifacts",
                "registered-tools",
                "assistant-previews",
                "value-schemas-v1",
                "per-tool-workflow-bindings",
            }
                .Concat(
                    catalog.Activities.ContainsKey("Managed Agent")
                        ? new[] { "brain-v1", "brain-profiles", "brain-callables",
                            "brain-discovery", "brain-setup-discovery" } : [])
                .Concat(
                    catalog.Resources.Any(r => r.Type == "environment")
                        ? new[] { "execution-environments" }
                        : [])
                .Concat(
                    catalog.Resources.Any(r => r.Type == "workspace")
                        ? new[] { "session-workspaces" }
                        : []),
            maxRecordPage = 100,
            maxSubscriptions = 4,
        };

    internal static Task<object> DiscoverModels(
        HttpContext ctx,
        Catalog catalog,
        string provider,
        bool refresh)
    {
        if (!catalog.Discover(Owner).Any(r => r.Type == "provider" && r.Id == provider))
            throw new ApiError(404, "unknown_provider_connection");
        return (
            ctx.RequestServices.GetService<IModelDiscovery>()
            ?? throw new ApiError(404, "discovery_unavailable")
        ).List(provider, refresh, ctx.RequestAborted);
    }

    /// <summary>Creates a session for the requested workflow.</summary>
    public static RunSession CreateSession(
        ISessionStore db,
        string owner,
        JsonElement p,
        string? fallback)
    {
        Fields.Object(p, "workflow", "workspaceId", "environmentId");
        string workflow = Fields.Text(p, "workflow", 128) ?? db.Default(owner) ?? fallback ?? "";
        return db.CreateSession(
            owner,
            workflow,
            workspaceId: Fields.Text(p, "workspaceId", 64),
            environmentId: Fields.Text(p, "environmentId", 64));
    }

    /// <summary>Returns a visible interaction by identifier.</summary>
    public static Decision Interaction(IHumanInteractions db, string owner, string id) =>
        db.Interactions(owner, id).SingleOrDefault()
        ?? throw new ApiError(404, "unknown_interaction");

    /// <summary>Submits an authorized response to an interaction.</summary>
    public static Decision Respond(IHumanInteractions db, string id, JsonElement p, string owner)
    {
        Decision decision = Interaction(db, owner, id);
        Fields.Object(p, "interactionId", "expectedRevision", "response", "idempotencyKey");
        if (Fields.Text(p, "interactionId", 64) is { } bodyId && bodyId != id)
            throw new ApiError(422, "id_mismatch");
        string response;
        if (decision.ResponseSchema != null)
        {
            if (!p.TryGetProperty("response", out JsonElement answer))
                throw new ApiError(422, "response_required");
            response = answer.GetRawText();
        }
        else if (decision.Kind == "structured")
        {
            if (!p.TryGetProperty("response", out JsonElement value))
                throw new ApiError(422, "invalid_response");
            Fields.Object(value, "answer");
            string answer =
                Fields.Text(value, "answer", 2048) ?? throw new ApiError(422, "answer_required");
            response = JsonSerializer.Serialize(new { answer });
        }
        else
            response =
                Fields.Text(p, "response", 2048) ?? throw new ApiError(422, "response_required");
        return db.Respond(
            owner,
            id,
            response,
            Fields.Number(p, "expectedRevision", -1),
            Fields.Key(Fields.Text(p, "idempotencyKey", 128)));
    }

    internal static object SubmitOrSelect(
        HttpContext ctx,
        IRunAdmission db,
        JsonElement request,
        string? fallback)
    {
        bool NeedsWorkflow() =>
            fallback == null && db.Default(Owner) == null
            && !request.TryGetProperty("sessionId", out _)
            && !request.TryGetProperty("workflow", out _);
        try
        {
            return ExecutionRoutes.Submit(ctx, db, request, fallback);
        }
        catch (ApiError error) when (GrantAccess.Id(ctx) == null
            && (error.Message == "workflow_required"
                || error.Message == "invalid_idempotency_key" && NeedsWorkflow()))
        {
            return new { selectionRequired = true, workflows = Workflows(db.Catalog) };
        }
    }

    /// <summary>Processes requests and subscriptions over a native WebSocket.</summary>
    public static async Task Socket(HttpContext ctx, SqliteDatabase db, string? fallback)
    {
        if (!ctx.WebSockets.IsWebSocketRequest || ctx.Request.Headers.ContainsKey("Origin"))
            throw new ApiError(400, "native_websocket_required");
        using WebSocket socket = await ctx.WebSockets.AcceptWebSocketAsync();
        using CancellationTokenSource lifetime = CancellationTokenSource.CreateLinkedTokenSource(
            ctx.RequestAborted);
        var session = new RpcSession(ctx, db, fallback, socket, lifetime);
        await session.Run();
    }
}

file sealed class RpcSession(
    HttpContext ctx,
    SqliteDatabase db,
    string? fallback,
    WebSocket socket,
    CancellationTokenSource lifetime)
{
    private readonly Dictionary<string, long?> subscriptions = new();
    private readonly Dictionary<string, ExecutionPreviews.Preview?> previews = new();
    private bool initialized;

    internal async Task Run()
    {
        int messageLimit = Capacity.Current.TransportBytes;
        Task<byte[]?> receive = Receive(socket, messageLimit, lifetime.Token);
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                if (subscriptions.Count > 0)
                    await Task.WhenAny(receive, Task.Delay(150, lifetime.Token));
                if (receive.IsCompleted || subscriptions.Count == 0)
                {
                    byte[]? bytes = await receive;
                    if (bytes == null)
                        break;
                    object message = await Process(bytes);
                    await Send(socket, message, lifetime.Token);
                    receive = Receive(socket, messageLimit, lifetime.Token);
                }
                await SendUpdates();
            }
        }
        catch (Exception e)
            when (e is OperationCanceledException or WebSocketException or IOException)
        {
        }
        finally
        {
            await Close(receive);
        }
    }

    private async Task Close(Task<byte[]?> receive)
    {
        await lifetime.CancelAsync();
        try
        {
            await receive;
        }
        catch (Exception e)
            when (e is WebSocketException or OperationCanceledException or IOException)
        {
        }
        if (socket.State == WebSocketState.CloseReceived)
            await socket.CloseOutputAsync(
                WebSocketCloseStatus.NormalClosure,
                null,
                CancellationToken.None);
    }

    private async Task SendUpdates()
    {
        foreach (string runId in subscriptions.Keys.ToArray())
        {
            ExecutionRecordChange change = db.Records.RecordChange(Owner, runId);
            if (subscriptions[runId] != change.Revision)
            {
                await Send(
                    socket,
                    new
                    {
                        jsonrpc = "2.0",
                        method = "execution/changed",
                        @params = change,
                    },
                    lifetime.Token);
                subscriptions[runId] = change.Revision;
            }
            if (
                previews.TryGetValue(runId, out ExecutionPreviews.Preview? prior)
                && db.Catalog.Previews.Read(runId) is { } preview
                && prior != preview
            )
            {
                await Send(
                    socket,
                    new
                    {
                        jsonrpc = "2.0",
                        method = "execution/preview",
                        @params = new
                        {
                            executionId = runId,
                            kind = preview.Kind,
                            invocationId = preview.Kind == "process.preview"
                                ? preview.Attempt : null,
                            text = preview.Text,
                            provisional = true,
                        },
                    },
                    lifetime.Token);
                previews[runId] = preview;
            }
        }
    }

    private static int RequestLimit(string method) => method switch
    {
        "run/submit" or "interaction/respond" => int.MaxValue,
        _ => 65536,
    };

    private async Task<object> Process(byte[] bytes)
    {
        JsonElement? id = null;
        string method = "";
        object message;
        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes);
            JsonElement request = document.RootElement;
            if (
                request.ValueKind != JsonValueKind.Object
                || !request.TryGetProperty("id", out JsonElement identifier)
                || identifier.ValueKind is not (JsonValueKind.String or JsonValueKind.Number)
            )
                throw new RpcError(-32600, "invalid_request");
            id = identifier.Clone();
            method = ReadMethod(request);
            JsonElement p = ReadParameters(request);
            if (method != "initialize" && !initialized)
                throw new RpcError(-32001, "initialize_required");
            if (bytes.Length > RequestLimit(method))
                throw new RpcError(-32600, "request_too_large");
            GrantAccess.Authorize(ctx, db.Access, method, p);
            db.Catalog.Access.Providers?.Refresh();
            db.Access.RefreshEnvironments();
            object? result = await Dispatch(method, p);
            message = new
            {
                jsonrpc = "2.0",
                id,
                result,
            };
        }
        catch (JsonException)
        {
            message = Error(id, -32700, "parse_error");
        }
        catch (InvalidOperationException)
        {
            message = Error(id, -32600, "invalid_request");
        }
        catch (RpcError error)
        {
            message = Error(id, error.Code, error.Message);
        }
        catch (Microsoft.Data.Sqlite.SqliteException error) when (error.SqliteErrorCode == 13)
        {
            message = Error(id, -32000, "storage_full");
        }
        catch (ApiError error)
        {
            if (error.Status == 403)
                GrantAccess.Denied(ctx, db.Access, method);
            message = Error(id, error.Status == 422 ? -32602 : -32000, error.Message);
        }
        return message;
    }

    private async Task<object?> Dispatch(string method, JsonElement p)
    {
        if (method.StartsWith("token/", StringComparison.Ordinal))
            return GrantAccess.Manage(ctx, db.Access, method, p);
        if (method.StartsWith("brain/", StringComparison.Ordinal))
            return await ctx.RequestServices.GetRequiredService<BrainApi>()
                .Request(method, p, GrantAccess.Id(ctx));
        if (method == "workflow/manage/compare")
            return db.Learning.ComparePublication(p);
        if (method.StartsWith("workflow/manage/", StringComparison.Ordinal))
        {
            return await ctx
                .RequestServices.GetRequiredService<WorkflowLibrary>()
                .Manage(method[16..], p, Owner, GrantAccess.Id(ctx));
        }
        if (AllowedFields.TryGetValue(method, out string[]? allowed))
            Fields.Object(p, allowed);
        return method.Split('/', 2)[0] switch
        {
            "document" => await ctx.RequestServices.GetRequiredService<DocumentRequests>()
                .Dispatch(Owner, method, p, lifetime.Token),
            "memory" => MemoryRequest(method, p),
            "execution" => ExecutionRequest(method, p),
            "session" => await SessionRequest(method, p),
            "run" => RunRequest(method, p),
            "interaction" => InteractionRequest(method, p),
            "type" => TypeRequest(method, p),
            _ => await CatalogRequest(method, p),
        };
    }

    private static bool Boolean(JsonElement value, string error = "expected_boolean")
    {
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ApiError(422, error);
        return value.GetBoolean();
    }

    private object? ExecutionRequest(string method, JsonElement p)
    {
        switch (method)
        {
            case "execution/subscribe":
            case "execution/unsubscribe":
                return Subscribe(method, p);
            case "execution/history":
                long limit = Fields.Number(p, "limit", 16);
                if (limit > 32)
                    throw new ApiError(422, "history_limit");
                return db.Records.History(Owner, Id(p, "workflow"), (int)limit);
            case "execution/metrics":
                Run current = db.Runs.Get(Owner, Id(p, "runId"));
                return db.Records.Snapshot(current.RunId);
            case "execution/annotate":
                return db.Records.Annotate(
                    Owner,
                    Id(p, "runId"),
                    Fields.Text(p, "note", 512) ?? throw new ApiError(422, "missing_note"));
            case "execution/topology":
                Run pinned = db.Runs.Get(Owner, Id(p, "runId"));
                WorkflowDesign? design = db.Catalog.DesignFor(pinned.WorkflowVersion);
                return new
                {
                    pinned.WorkflowVersion,
                    design = design == null
                        ? null
                        : new
                        {
                            design.Start,
                            rows = design.Rows.Select(
                                row => new
                                {
                                    row.Id,
                                    row.Kind,
                                    row.Title,
                                    routes = row.Routes.Select(
                                        route => new
                                        {
                                            route.Id,
                                            route.Label,
                                            route.To,
                                        }),
                                }),
                        },
                };
            case "execution/artifacts":
                return db.Tools.ToolArtifacts(Owner, Id(p, "runId"));
            case "execution/artifact":
                return db.Tools.ToolArtifact(
                    Owner,
                    Id(p, "runId"),
                    Id(p, "artifactId"),
                    Fields.Number(p, "offset", 0));
            default:
                return ExecutionRecord(db.Records, db.Blocks, method, p);
        }
    }

    private object? Subscribe(string method, JsonElement p)
    {
        switch (method)
        {
            case "execution/subscribe":
                Run run = db.Runs.Get(Owner, Id(p, "executionId"));
                if (!subscriptions.ContainsKey(run.RunId) && subscriptions.Count >= 4)
                    throw new ApiError(429, "subscription_capacity");
                if (p.TryGetProperty("previews", out JsonElement enabled))
                {
                    if (enabled.ValueKind == JsonValueKind.True)
                        previews[run.RunId] = null;
                    else if (enabled.ValueKind != JsonValueKind.False)
                        throw new ApiError(422, "invalid_previews");
                    else
                        previews.Remove(run.RunId);
                }
                else
                    previews.Remove(run.RunId);
                subscriptions[run.RunId] = null;
                return new { subscribed = true };
            case "execution/unsubscribe":
                previews.Remove(Id(p, "executionId"));
                return new { removed = subscriptions.Remove(Id(p, "executionId")) };
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    private object MemoryRequest(string method, JsonElement p) =>
        method switch
        {
            "memory/search" => db.Documents.FindNotes(
                GrantAccess.Id(ctx) is { } id ? new GrantCaller(id) : null,
                new(
                    Fields.Text(p, "query", 256) ?? "",
                    Fields.Text(p, "runId", 64),
                    Fields.Number(p, "offset", 0))),
            "memory/forget" => db.Documents.ForgetMemory(
                Owner,
                Id(p, "runId"),
                Fields.Number(p, "expectedRevision", -1)),
            "memory/save" => db.Documents.SaveMemory(
                Owner,
                Id(p, "runId"),
                Fields.Text(p, "text", 2048) ?? throw new ApiError(422, "missing_text"),
                Fields.Number(p, "expectedRevision", -1)),
            _ => throw new RpcError(-32601, "method_not_found"),
        };

    private async Task<object?> SessionRequest(string method, JsonElement p)
    {
        switch (method)
        {
            case "session/start":
                return CreateSession(db.Sessions, Owner, p, fallback);
            case "session/attach":
                Fields.Object(p, "sessionId", "name", "text");
                LocalTools files =
                    ctx.RequestServices.GetService<LocalTools>()
                    ?? throw new ApiError(403, "workspace_unavailable");
                return await files.AttachAsync(
                    db.Sessions.Session(Owner, Id(p, "sessionId")),
                    p,
                    lifetime.Token);
            case "session/transcript":
                return db.Sessions.Transcript(Owner, Id(p, "sessionId"));
            case "session/children":
                return db.Sessions.ChildSessions(Owner, Id(p, "sessionId"), null);
            case "session/close-child":
                return db.Sessions.ChildSessions(Owner, Id(p, "sessionId"), Id(p, "name"));
            case "session/list":
                return db.Sessions.Sessions(
                    Owner,
                    p.TryGetProperty("archived", out JsonElement flag) && Boolean(flag));
            case "session/rename":
                return db.Sessions.LabelSession(
                    Owner,
                    Id(p, "sessionId"),
                    Fields.Text(p, "title", 96) ?? throw new ApiError(422, "missing_title"),
                    null);
            case "session/archive":
                return db.Sessions.LabelSession(
                    Owner,
                    Id(p, "sessionId"),
                    null,
                    p.TryGetProperty("archived", out JsonElement archive)
                        ? Boolean(archive)
                        : throw new ApiError(422, "missing_archived"));
            case "session/get":
                return db.Sessions.SessionDetails(Owner, Id(p, "sessionId"));
            case "session/continue":
                return db.Sessions.ContinueSession(Owner, Id(p, "sessionId"), Id(p, "runId"));
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    private object? TypeRequest(string method, JsonElement p)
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
                return db.Catalog.Types;
            case "type/register" or "type/validate" or "type/retire":
                return ctx
                    .RequestServices.GetRequiredService<TypeAdministration>()
                    .Manage(method[5..], p);
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    private object? RunRequest(string method, JsonElement p)
    {
        switch (method)
        {
            case "run/submit":
                return SubmitOrSelect(ctx, db.Runs, p, fallback);
            case "run/list":
                return db.Runs.List(Owner);
            case "run/get":
                return db.Runs.Get(Owner, Id(p, "runId"));
            case "run/cancel":
                return db.Runs.Cancel(Owner, Id(p, "runId"));
            case "run/input":
                throw new ApiError(409, "unsupported_checkpoint");
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    private object? InteractionRequest(string method, JsonElement p)
    {
        switch (method)
        {
            case "interaction/list":
                return db.Runs.Interactions(Owner, run: Fields.Text(p, "runId", 64));
            case "interaction/get":
                return Interaction(db.Runs, Owner, Id(p, "interactionId"));
            case "interaction/respond":
                return Respond(db.Runs, Id(p, "interactionId"), p, Owner);
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }

    private async Task<object?> CatalogRequest(string method, JsonElement p)
    {
        switch (method)
        {
            case "initialize":
                if (Fields.Number(p, "protocolVersion", 1) != 1)
                    throw new ApiError(422, "unsupported_version");
                initialized = true;
                return GrantAccess.Id(ctx) == null
                    ? Capabilities(db.Catalog)
                    : new { protocolVersion = 1, features = new[] { "scoped-grants" } };
            case "models/list":
                Fields.Object(p, "provider");
                return await DiscoverModels(ctx, db.Catalog, Id(p, "provider"), false);
            case "environment/get":
                Fields.Object(p, "environmentId");
                string environment = Id(p, "environmentId");
                return db.Catalog.Discover(Owner)
                    .SingleOrDefault(r => r.Type == "environment" && r.Id == environment)
                    ?? throw new ApiError(404, "unknown_environment");
            case "resource/list":
                return db.Catalog.Discover(Owner);
            case "tool/list":
                return db.Catalog.DiscoverTools(Owner);
            case "workflow/list":
                return Protocol.Workflows(db.Catalog);
            case "workflow/default":
                Fields.Object(p, "workflow");
                return new
                {
                    workflow = db.Sessions.SetDefault(
                    Owner,
                    Fields.Text(p, "workflow", 128))
                };
            case "usage/get":
                return db.Records.GetUsage(
                    Owner,
                    Id(p, "runId"),
                    !p.TryGetProperty("inclusive", out JsonElement inclusive)
                        || Boolean(inclusive, "invalid_inclusive"));
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }
}

file static class RpcWire
{
    internal static string ReadMethod(JsonElement request)
    {
        if (
            !request.TryGetProperty("jsonrpc", out JsonElement version)
            || !version.ValueEquals("2.0")
            || !request.TryGetProperty("method", out JsonElement method)
            || method.ValueKind != JsonValueKind.String
        )
            throw new RpcError(-32600, "invalid_request");
        return method.GetString()!;
    }

    internal static JsonElement ReadParameters(JsonElement request)
    {
        JsonElement p = request.TryGetProperty("params", out JsonElement parameters)
            ? parameters
            : Empty;
        if (p.ValueKind != JsonValueKind.Object)
            throw new RpcError(-32602, "invalid_params");
        return p;
    }

    internal static readonly Dictionary<string, string[]> AllowedFields = new(
        StringComparer.Ordinal)
    {
        ["initialize"] = ["protocolVersion"],
        ["tool/list"] = [],
        ["resource/list"] = [],
        ["workflow/list"] = [],
        ["run/list"] = [],
        ["memory/search"] = ["query", "runId", "offset"],
        ["memory/forget"] = ["runId", "expectedRevision"],
        ["memory/save"] = ["runId", "text", "expectedRevision"],
        ["session/list"] = ["archived"],
        ["session/rename"] = ["sessionId", "title"],
        ["session/archive"] = ["sessionId", "archived"],
        ["usage/get"] = ["runId", "inclusive"],
        ["execution/artifact"] = ["runId", "artifactId", "offset"],
        ["execution/artifacts"] = ["runId"],
        ["execution/model-evidence"] = ["executionId", "invocationId", "direction"],
        ["execution/topology"] = ["runId"],
        ["run/get"] = ["runId"],
        ["run/cancel"] = ["runId"],
        ["execution/metrics"] = ["runId"],
        ["interaction/list"] = ["runId"],
        ["session/continue"] = ["sessionId", "runId"],
        ["session/transcript"] = ["sessionId"],
        ["session/children"] = ["sessionId"],
        ["session/close-child"] = ["sessionId", "name"],
        ["session/get"] = ["sessionId"],
        ["interaction/get"] = ["interactionId"],
        ["execution/subscribe"] = ["executionId", "previews"],
        ["execution/unsubscribe"] = ["executionId"],
        ["execution/annotate"] = ["runId", "note"],
        ["execution/list"] = ["after", "limit", "workflow", "status"],
        ["execution/detail"] = ["executionId"],
        ["execution/occurrences"] = ["executionId", "after", "limit"],
        ["execution/occurrence"] = ["executionId", "occurrenceId"],
        ["execution/value-evidence"] = ["executionId", "occurrenceId", "direction", "portId"],
        ["execution/models"] = ["executionId", "after", "limit"],
        ["execution/tool-evidence"] = ["executionId", "invocationId"],
        ["execution/expire-evidence"] = ["executionId"],
        ["execution/children"] = ["executionId", "after", "limit"],
        ["execution/tools"] = ["executionId", "after", "limit"],
        ["execution/history"] = ["workflow", "limit"],
    };

    internal static readonly JsonElement Empty = JsonSerializer.SerializeToElement(new { });

    internal sealed class RpcError(int code, string message) : Exception(message)
    {
        public int Code => code;
    }

    internal static object Error(JsonElement? id, int code, string message) =>
        new
        {
            jsonrpc = "2.0",
            id,
            error = new { code, message },
        };

    internal static async Task<byte[]?> Receive(WebSocket socket, int limit, CancellationToken ct)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(
            ct);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        using var stream = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            ValueWebSocketReceiveResult part = await socket.ReceiveAsync(
                buffer.AsMemory(),
                deadline.Token);
            if (part.MessageType == WebSocketMessageType.Close)
                return null;
            if (part.MessageType != WebSocketMessageType.Text || stream.Length + part.Count > limit)
                throw new IOException("Unsupported message type or size");
            stream.Write(buffer, 0, part.Count);
            if (part.EndOfMessage)
                return stream.ToArray();
        }
    }

    internal static async Task Send(WebSocket socket, object value, CancellationToken ct)
    {
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(
            ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        await socket.SendAsync(
            JsonSerializer.SerializeToUtf8Bytes(value, JsonSerializerOptions.Web).AsMemory(),
            WebSocketMessageType.Text,
            true,
            deadline.Token);
    }
}
