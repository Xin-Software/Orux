using Orux.Application;
using Orux.Tools;
using System.Text.Json;
using static Orux.Hosting.Protocol;
using static Orux.Hosting.RpcWire;

namespace Orux.Hosting;

internal static class SessionRequests
{
    internal static async Task<object?> Handle(
        IQueryBus queries,
        ICommandBus commands,
        HttpContext ctx,
        string? fallback,
        string method,
        JsonElement p,
        CancellationToken ct)
    {
        switch (method)
        {
            case "session/start":
                return CreateSession(queries, commands, Owner, p, fallback);
            case "session/attach":
                Fields.Object(p, "sessionId", "name", "text");
                LocalTools files =
                    ctx.RequestServices.GetService<LocalTools>()
                    ?? throw new ApiError(403, "workspace_unavailable");
                return await files.AttachAsync(
                    queries.Get<GetSessionQuery, RunSession>(
                        new(Owner, Id(p, "sessionId"))).Require(),
                    p,
                    ct);
            case "session/transcript":
                return queries.Get<TranscriptQuery, object>(
                    new(Owner, Id(p, "sessionId"))).Require();
            case "session/children":
                return commands.Send<ChildSessionsCommand, object>(
                    new(Owner, Id(p, "sessionId"), null)).Require();
            case "session/close-child":
                return commands.Send<ChildSessionsCommand, object>(
                    new(Owner, Id(p, "sessionId"), Id(p, "name"))).Require();
            case "session/list":
                return queries.Get<ListSessionsQuery, List<RunSession>>(
                    new(
                        Owner,
                        p.TryGetProperty("archived", out JsonElement flag)
                            && RpcSession.Boolean(flag))).Require();
            case "session/rename":
                return commands.Send<LabelCommand, RunSession>(
                    new(
                        Owner,
                        Id(p, "sessionId"),
                        Fields.Text(p, "title", 96) ?? throw new ApiError(422, "missing_title"),
                        null)).Require();
            case "session/archive":
                return commands.Send<LabelCommand, RunSession>(
                    new(
                        Owner,
                        Id(p, "sessionId"),
                        null,
                        p.TryGetProperty("archived", out JsonElement archive)
                            ? RpcSession.Boolean(archive)
                            : throw new ApiError(422, "missing_archived"))).Require();
            case "session/get":
                return queries.Get<SessionDetailsQuery, RunSession>(
                    new(Owner, Id(p, "sessionId"))).Require();
            case "session/continue":
                return commands.Send<ContinueSessionCommand, Run>(
                    new(Owner, Id(p, "sessionId"), Id(p, "runId"))).Require();
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }
}
