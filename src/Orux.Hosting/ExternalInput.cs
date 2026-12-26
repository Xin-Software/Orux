using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Orux.Hosting;

public sealed partial class Delegation
{
    /// <summary>Submits a response to the current external checkpoint.</summary>
    public Task<IResult> Respond(HttpContext ctx, SqliteDatabase db, string id) =>
        Respond(ctx, db.Events, db.Catalog.Secrets, id);

    internal async Task<IResult> Respond(
        HttpContext ctx,
        EventIngressStore events,
        ProtectedValues secrets,
        string id)
    {
        if (contract.Respond == null || contract.InputState == null
            || contract.CheckpointField == null)
            throw new ApiError(403, "external_input_disabled");
        using JsonDocument doc = await JsonDocument.ParseAsync(
            ctx.Request.Body,
            cancellationToken: ctx.RequestAborted);
        JsonElement data = doc.RootElement;
        Fields.Object(data, "checkpoint", "response", "idempotencyKey");
        string? checkpoint = Fields.Text(data, "checkpoint", 128);
        if (string.IsNullOrEmpty(checkpoint)
            || !checkpoint.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ApiError(422, "invalid_checkpoint");
        string answer = Fields.Text(
            data,
            "response",
            2048) ?? throw new ApiError(
            422,
            "missing_response");
        secrets.Reject(answer);
        string key = Fields.Key(Fields.Text(data, "idempotencyKey", 128));
        string digest = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(
            answer)));
        string? saved = events.ExternalDecision(id, key, checkpoint, digest);
        if (saved != null)
            return Receipt(saved);
        string target = events.ExternalInputTarget(id, Revision);
        using var status = new HttpRequestMessage(
            HttpMethod.Get,
            contract.Status.Replace("{id}", target));
        using JsonDocument current = await JsonAsync(status, ctx.RequestAborted);
        string? state = Fields.Text(current.RootElement, contract.StateField, 128);
        if (state == contract.HumanOnlyState)
            throw new ApiError(403, "external_human_required");
        if (state != contract.InputState || Fields.Text(
            current.RootElement,
            contract.CheckpointField,
            128) != checkpoint)
            throw new ApiError(409, "stale_checkpoint");
        (string? operation, string? existing) = events.ExternalDecisionIntent(
            id,
            key,
            checkpoint,
            digest);
        if (existing != null)
            return Receipt(existing);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            contract.Respond.Replace("{id}", target))
        {
            Content = new StringContent(
                JsonSerializer.Serialize(
                new { checkpoint, response = answer }),
                Encoding.UTF8,
                "application/json")
        };
        request.Headers.Add("If-Match", "\"" + checkpoint + "\"");
        request.Headers.Add("Idempotency-Key", operation);
        return await SubmitDecision(events, id, key, request);
    }

    /// <summary>Submits a cancellation for the external run.</summary>
    public Task<IResult> Cancel(HttpContext ctx, SqliteDatabase db, string id) =>
        Cancel(ctx, db.Events, id);

    internal async Task<IResult> Cancel(HttpContext ctx, EventIngressStore events, string id)
    {
        if (contract.Cancel == null)
            throw new ApiError(403, "remote_cancel_disabled");
        using JsonDocument doc = await JsonDocument.ParseAsync(
            ctx.Request.Body,
            cancellationToken: ctx.RequestAborted);
        Fields.Object(doc.RootElement, "idempotencyKey");
        string key = Fields.Key(Fields.Text(doc.RootElement, "idempotencyKey", 128));
        // This reserved operation cannot collide with any validated checkpoint identifier.
        const string cancel = "!cancel";
        string? saved = events.ExternalDecision(id, key, cancel, cancel);
        if (saved != null)
            return Receipt(saved);
        string target = events.ExternalInputTarget(id, Revision);
        (string? operation, string? existing) = events.ExternalDecisionIntent(
            id,
            key,
            cancel,
            cancel);
        if (existing != null)
            return Receipt(existing);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            contract.Cancel.Replace("{id}", target));
        request.Headers.Add("Idempotency-Key", operation);
        return await SubmitDecision(events, id, key, request);
    }

    private async Task<IResult> SubmitDecision(
        EventIngressStore events,
        string id,
        string key,
        HttpRequestMessage request)
    {
        try
        {
            // After recording intent, let the bounded upstream write outlast the caller.
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead);
            string outcome = response switch
            {
                { IsSuccessStatusCode: true } => "accepted",
                { StatusCode: HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict }
                    => "stale",
                _ => "uncertain"
            };
            events.ExternalDecisionOutcome(id, key, outcome);
            return Receipt(outcome);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            events.ExternalDecisionOutcome(id, key, "uncertain");
            return Receipt("uncertain");
        }
    }

    private static IResult Receipt(string outcome) => outcome switch
    {
        "accepted" => Results.Accepted(value: new { outcome }),
        "stale" => throw new ApiError(409, "stale_checkpoint"),
        _ => throw new ApiError(409, "external_response_uncertain")
    };
}
