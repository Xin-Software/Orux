using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.AI;

// Keep provider directives out of stored context, workflow inputs and other adapters.
internal sealed class OpenAIBreakpoints(HttpMessageHandler inner, bool stable)
    : DelegatingHandler(inner)
{
    internal static bool Supported(string model) => model is "gpt-6-luna" or "gpt-6-sol";

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (request.Content is { } original && request.Method == HttpMethod.Post
            && request.RequestUri?.AbsolutePath.EndsWith("/responses", StringComparison.Ordinal)
                == true)
        {
            byte[] data = await original.ReadAsByteArrayAsync(cancellationToken);
            byte[]? marked = Render(data, Capacity.Current.RequestBytes, stable);
            if (marked != null)
            {
                var replacement = new ByteArrayContent(marked);
                replacement.Headers.ContentType = original.Headers.ContentType
                    ?? new MediaTypeHeaderValue("application/json");
                request.Content = replacement;
                original.Dispose();
            }
        }
        return await base.SendAsync(request, cancellationToken);
    }

    // Responses can promote optional arguments to required when strict is absent.
    // Preserve the declared contract independently of the selected cache policy.
    private static byte[]? Render(byte[] data, int limit, bool stable)
    {
        if (JsonNode.Parse(data) is not JsonObject body)
            return null;
        bool changed = false;
        if (body["tools"] is JsonArray tools)
        {
            foreach (JsonObject tool in tools.OfType<JsonObject>())
            {
                if ((string?)tool["type"] != "function" || tool.ContainsKey("strict"))
                    continue;
                tool["strict"] = false;
                changed = true;
            }
        }
        byte[]? normalized = changed ? JsonSerializer.SerializeToUtf8Bytes(body) : null;
        if (normalized?.Length > limit)
            throw new InvalidDataException("request_too_large");
        return stable ? Mark(normalized ?? data, limit) ?? normalized : normalized;
    }

    internal static byte[]? Mark(byte[] data, int limit)
    {
        if (data.Length >= limit || JsonNode.Parse(data) is not JsonObject body
            || body["input"] is not JsonArray messages)
            return null;
        // Keep the provider's automatic endpoint on the newest user or tool result.
        // Never split a message, change the order or insert a marker into a tool exchange.
        int instructions = 0;
        while (instructions < messages.Count
            && (string?)messages[instructions]?["role"] is "system" or "developer")
            instructions++;
        bool marked = instructions > 0 && MarkText(messages[instructions - 1]);
        int first = instructions;
        if (first + 1 < messages.Count && (string?)messages[first]?["role"] == "user")
            marked |= MarkText(messages[first]);
        if (!marked)
            return null;
        byte[] output = JsonSerializer.SerializeToUtf8Bytes(body);
        return output.Length <= limit ? output : null;
    }

    private static bool MarkText(JsonNode? message)
    {
        if (message?["content"] is JsonArray { Count: > 0 } parts
            && parts[^1] is JsonObject part && (string?)part["type"] == "input_text")
        {
            part["prompt_cache_breakpoint"] = new JsonObject { ["mode"] = "explicit" };
            return true;
        }
        if (message?["content"] is not JsonValue value || !value.TryGetValue(out string? text)
            || string.IsNullOrWhiteSpace(text))
            return false;
        message["content"] = new JsonArray(
            new JsonObject
            {
                ["type"] = "input_text",
                ["text"] = text,
                ["prompt_cache_breakpoint"] = new JsonObject { ["mode"] = "explicit" },
            }
        );
        return true;
    }
}
