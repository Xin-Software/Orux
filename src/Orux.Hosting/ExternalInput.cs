using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Orux.Hosting;

public sealed partial class Delegation
{
    /// <summary>Submits an operator response to the current external checkpoint.</summary>
    public async Task<IResult> Respond(HttpContext ctx, RunStore db, string id)
    {
        if (!Protocol.Principal(ctx).IsOperator)
            throw new ApiError(403, "operator_required");
        if (contract.Respond == null || contract.InputState == null
            || contract.CheckpointField == null)
            throw new ApiError(403, "external_input_disabled");
        using JsonDocument doc = await JsonDocument.ParseAsync(
            ctx.Request.Body,
            cancellationToken: ctx.RequestAborted
        );
        JsonElement data = doc.RootElement;
        Fields.Object(data, "checkpoint", "response", "idempotencyKey");
        string? checkpoint = Fields.Text(data, "checkpoint", 128);
        if (string.IsNullOrEmpty(checkpoint)
            || !checkpoint.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            throw new ApiError(422, "invalid_checkpoint");
        string answer = Fields.Text(
            data,
            "response",
            2048
        ) ?? throw new ApiError(
            422,
            "missing_response"
        );
        db.Catalog.Secrets.Reject(answer);
        string key = Fields.Key(Fields.Text(data, "idempotencyKey", 128));
        string digest = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(
            answer
        )
        )
        );
        string? saved = db.ExternalDecision(id, key, checkpoint, digest);
        if (saved != null)
            return Receipt(saved);
        string target = db.ExternalInputTarget(id, Revision);
        using var status = new HttpRequestMessage(
            HttpMethod.Get,
            contract.Status.Replace("{id}", target)
        );
        using JsonDocument current = await JsonAsync(status, ctx.RequestAborted);
        string? state = Fields.Text(current.RootElement, contract.StateField, 128);
        if (state == contract.HumanOnlyState)
            throw new ApiError(403, "external_human_required");
        if (state != contract.InputState || Fields.Text(
            current.RootElement,
            contract.CheckpointField,
            128
        ) != checkpoint)
            throw new ApiError(409, "stale_checkpoint");
        (string? operation, string? existing) = db.ExternalDecisionIntent(
            id,
            key,
            checkpoint,
            digest,
            Protocol.Owner(ctx)
        );
        if (existing != null)
            return Receipt(existing);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            contract.Respond.Replace("{id}", target)
        )
        {
            Content = new StringContent(
                JsonSerializer.Serialize(
                new { checkpoint, response = answer }
            ),
                Encoding.UTF8,
                "application/json"
            )
        };
        request.Headers.Add("If-Match", "\"" + checkpoint + "\"");
        request.Headers.Add("Idempotency-Key", operation);
        return await SubmitDecision(db, id, key, request);
    }

    /// <summary>Submits an operator cancellation for the external run.</summary>
    public async Task<IResult> Cancel(HttpContext ctx, RunStore db, string id)
    {
        if (!Protocol.Principal(ctx).IsOperator)
            throw new ApiError(403, "operator_required");
        if (contract.Cancel == null)
            throw new ApiError(403, "remote_cancel_disabled");
        using JsonDocument doc = await JsonDocument.ParseAsync(
            ctx.Request.Body,
            cancellationToken: ctx.RequestAborted
        );
        Fields.Object(doc.RootElement, "idempotencyKey");
        string key = Fields.Key(Fields.Text(doc.RootElement, "idempotencyKey", 128));
        // This reserved operation cannot collide with any validated checkpoint identifier.
        const string cancel = "!cancel";
        string? saved = db.ExternalDecision(id, key, cancel, cancel);
        if (saved != null)
            return Receipt(saved);
        string target = db.ExternalInputTarget(id, Revision);
        (string? operation, string? existing) = db.ExternalDecisionIntent(
            id,
            key,
            cancel,
            cancel,
            Protocol.Owner(ctx)
        );
        if (existing != null)
            return Receipt(existing);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            contract.Cancel.Replace("{id}", target)
        );
        request.Headers.Add("Idempotency-Key", operation);
        return await SubmitDecision(db, id, key, request);
    }

    private async Task<IResult> SubmitDecision(
        RunStore db,
        string id,
        string key,
        HttpRequestMessage request
    )
    {
        try
        {
            // After recording intent, let the bounded upstream write outlast the caller.
            using HttpResponseMessage response = await http.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead
            );
            string outcome = response switch
            {
                { IsSuccessStatusCode: true } => "accepted",
                { StatusCode: HttpStatusCode.PreconditionFailed or HttpStatusCode.Conflict }
                    => "stale",
                _ => "uncertain"
            };
            db.ExternalDecisionOutcome(id, key, outcome);
            return Receipt(outcome);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            db.ExternalDecisionOutcome(id, key, "uncertain");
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
