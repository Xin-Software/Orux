using System.ClientModel.Primitives;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.Core;

namespace Orux.AI;

internal static class CacheReporting
{
    internal static CacheWrites? Read(ChatResponse response)
    {
        if (response.RawRepresentation is StatelessResponses.Receipt receipt)
            return Read(response, receipt.Usage, "input_tokens_details");
        if (response.RawRepresentation is not OpenAI.Chat.ChatCompletion { Usage: { } usage })
            return null;
        using var data = JsonDocument.Parse(ModelReaderWriter.Write(usage).ToMemory());
        return Read(response, data.RootElement, "prompt_tokens_details");
    }

    private static CacheWrites? Read(ChatResponse response, JsonElement usage, string field)
    {
        if (usage.ValueKind != JsonValueKind.Object)
            return null;
        if (!usage.TryGetProperty(field, out JsonElement details)
            || Number(details, "cache_write_tokens") is not long total
            || response.Usage?.InputTokenCount is not long input
            || total > input - (response.Usage.CachedInputTokenCount ?? 0))
            return null;
        if (details.TryGetProperty("cache_write_tokens_details", out JsonElement split)
            && Number(split, "ttl_30m_tokens") is long brief
            && Number(split, "ttl_12h_tokens") is long extended
            && brief == total - extended)
            return new(total, brief, extended);
        return new(total, null, null);
    }

    private static long? Number(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object
            || !parent.TryGetProperty(name, out JsonElement value)
            || value.ValueKind != JsonValueKind.Number)
            return null;
        return value.TryGetInt64(out long count) && count >= 0 ? count : null;
    }
}
