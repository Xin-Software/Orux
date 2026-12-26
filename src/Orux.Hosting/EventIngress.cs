using Orux.Core;
using Orux.Persistence.Sqlite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Orux.Hosting;

/// <summary>Validates and receives external workflow events.</summary>
public sealed class EventIngress(string source, string[] secrets, byte[]? apiToken)
{
    private const int MaxBodyBytes = 16384;

    /// <summary>Authenticates and routes a supported external event.</summary>
    public Task<IResult> Receive(HttpContext context, SqliteDatabase store) =>
        ReceiveVerified(context, () => (store.Events, store.Catalog.Secrets));

    internal async Task<IResult> ReceiveVerified(
        HttpContext context,
        Func<(EventIngressStore Events, ProtectedValues Values)> resolve)
    {
        IHeaderDictionary headers = context.Request.Headers;
        string timestamp = headers["Orux-Timestamp"].ToString();
        string id = headers["Orux-Event-Id"].ToString();
        string signature = headers["Orux-Signature"].ToString();
        if (!long.TryParse(
            timestamp,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out long seconds) ||
            Math.Abs((decimal)DateTimeOffset.UtcNow.ToUnixTimeSeconds() - seconds) > 300 ||
            !Guid.TryParseExact(id, "N", out _))
            throw new ApiError(401, "invalid_signature");
        byte[] bytes = await ReadBodyAsync(context.Request, context.RequestAborted);
        Verify(headers, timestamp, id, signature, bytes);
        using JsonDocument doc = JsonDocument.Parse(bytes);
        JsonElement value = doc.RootElement;
        CheckEnvelope(value, id, seconds);
        string run = Fields.Text(value, "runId", 64) ?? throw new ApiError(422, "missing_run");
        if (!value.TryGetProperty("payload", out JsonElement payload))
            throw new ApiError(422, "missing_payload");
        (EventIngressStore events, ProtectedValues values) = resolve();
        if (Fields.Text(value, "type", 64) == "task.changed")
        {
            Fields.Object(payload);
            events.WakeExternal(
                source + "/" + id,
                run,
                Convert.ToHexString(SHA256.HashData(bytes)));
            return Results.Accepted(value: new { eventId = id, runId = run });
        }
        Fields.Object(payload, "value");
        string result = Fields.Text(payload, "value", 2048)
            ?? throw new ApiError(422, "missing_value");
        values.Reject(result);
        events.ReceiveEvent(
            source + "/" + id,
            run,
            result,
            Convert.ToHexString(SHA256.HashData(bytes)));
        return Results.Accepted(value: new { eventId = id, runId = run });
    }

    private static async Task<byte[]> ReadBodyAsync(
        HttpRequest request,
        CancellationToken cancellation)
    {
        if (request.ContentLength > MaxBodyBytes)
            throw new ApiError(413, "event_too_large");
        using var body = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            int remaining = MaxBodyBytes + 1 - (int)body.Length;
            int count = Math.Min(buffer.Length, remaining);
            int read = await request.Body.ReadAsync(buffer.AsMemory(0, count), cancellation);
            if (read == 0)
                break;
            body.Write(buffer, 0, read);
            if (body.Length > MaxBodyBytes)
                throw new ApiError(413, "event_too_large");
        }
        return body.ToArray();
    }

    private void Verify(
        IHeaderDictionary headers,
        string timestamp,
        string id,
        string signature,
        byte[] bytes)
    {
        bool verified = false;
        if (headers.ContainsKey("Authorization"))
        {
            verified = apiToken != null && signature.Length == 0
                && BearerToken.Matches(headers, apiToken);
        }
        else if (signature.Length == 64)
        {
            byte[] supplied;
            try
            {
                supplied = Convert.FromHexString(signature);
            }
            catch (FormatException)
            {
                throw new ApiError(401, "invalid_signature");
            }
            foreach (string secret in secrets)
            {
                using IncrementalHash hmac = IncrementalHash.CreateHMAC(
                    HashAlgorithmName.SHA256,
                    Encoding.UTF8.GetBytes(secret));
                hmac.AppendData(Encoding.UTF8.GetBytes(timestamp + "." + id + "."));
                hmac.AppendData(bytes);
                verified |= CryptographicOperations.FixedTimeEquals(
                    hmac.GetHashAndReset(),
                    supplied);
            }
        }
        if (!verified)
            throw new ApiError(401, "invalid_signature");
    }

    private void CheckEnvelope(JsonElement value, string id, long seconds)
    {
        Fields.Object(
            value,
            "schemaVersion",
            "eventId",
            "source",
            "type",
            "runId",
            "timestamp",
            "payload");
        if (Fields.Number(value, "schemaVersion", 0) != 1
            || Fields.Text(value, "eventId", 64) != id
            || Fields.Text(value, "source", 64) != source)
            throw new ApiError(422, "invalid_event_envelope");
        if (Fields.Text(value, "type", 64) is not ("input.available" or "task.changed")
            || Fields.Number(value, "timestamp", -1) != seconds)
            throw new ApiError(422, "invalid_event_envelope");
    }
}
