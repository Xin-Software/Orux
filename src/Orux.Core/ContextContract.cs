using System.Text.Json;

namespace Orux.Core;

/// <summary>Defines the portable, caller-owned message contract.</summary>
/// <remarks>Context is data, never authority.</remarks>
public static class ContextContract
{
    /// <summary>The maximum number of messages in a context object.</summary>
    public const int MaximumMessages = 1024;

    /// <summary>The native schema that validates context objects.</summary>
    public static JsonElement Schema { get; } =
        JsonSerializer.SerializeToElement(new { type = "context" });

    /// <summary>Gets the schema for composing a new context.</summary>
    public static JsonElement ContextInput { get; } = JsonSerializer.SerializeToElement(
        new
        {
            type = "object",
            properties = new
            {
                message = new { type = "string" },
                instructions = new { type = "string" },
                skills = SkillDefinition.Collection,
            },
            required = new[] { "message" },
            additionalProperties = false,
        }
    );

    private const string ImageMediaTypes = """["image/png","image/jpeg","image/webp"]""";

    /// <summary>The structural schema for property bindings on a context object.</summary>
    public static JsonElement Structure { get; } = JsonSerializer.Deserialize<JsonElement>(
        $$$$"""
            {"type":"object","properties":{"skills":{{{{SkillDefinition.Collection}}}},
            "messages":{"type":"array","maxItems":1024,"items":{
          "type":"object","properties":{
            "role":{"type":"string","enum":["system","user","assistant","tool"]},
            "content":{"type":"array","maxItems":32,"items":{"type":"object","properties":{
              "kind":{"type":"string","enum":["text","call","result","image"]},
              "text":{"type":"string"},"callId":{"type":"string","maxLength":128},
              "name":{"type":"string","maxLength":128},"arguments":{"type":"object"},
              "data":{"type":"string"},"mediaType":{"type":"string","enum":{{{{ImageMediaTypes}}}}}
            },"required":["kind"],"additionalProperties":true}}
          },"required":["role","content"],"additionalProperties":false}
        }},"required":["messages"],"additionalProperties":false}
        """
    );

    /// <summary>Checks the context structure, content roles, and call sequencing.</summary>
    public static void Validate(
        JsonElement context,
        bool allowPendingCalls = true,
        Capacity? policy = null
    ) => ValidateAndMeasure(context, allowPendingCalls, policy);

    internal static int ValidateAndMeasure(
        JsonElement context,
        bool allowPendingCalls,
        Capacity? policy
    )
    {
        if (context.ValueKind != JsonValueKind.Object)
            throw ValueSchema.Error("context", "Expected a bounded Context object.");
        int bytes = Capacity.Size(context);
        Capacity.Check("context", bytes, (policy ?? Capacity.Safety).ContextBytes);
        // The native context schema invokes this validator; compile the structural view
        // separately to avoid recursion. Its node validation uses the Context byte budget.
        ValueSchema.Compile(Structure).ValidateStructure(context);
        var pending = new HashSet<string>(StringComparer.Ordinal);
        var calls = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement message in context.GetProperty("messages").EnumerateArray())
        {
            string? role = message.GetProperty("role").GetString();
            if (pending.Count > 0 && role != "tool")
                throw ValueSchema.Error(
                    "context.messages",
                    "Resolve outstanding calls before adding another message."
                );
            JsonElement contents = message.GetProperty("content");
            if (contents.GetArrayLength() == 0)
                throw ValueSchema.Error("context.content", "Empty message content.");
            foreach (JsonElement part in contents.EnumerateArray())
            {
                CheckFields(part, role);
                CheckContent(part, calls, pending);
            }
        }
        if (!allowPendingCalls && pending.Count > 0)
            throw ValueSchema.Error(
                "context",
                "Tool results are required before requesting inference."
            );
        return bytes;
    }

    private static void CheckFields(JsonElement part, string? role)
    {
        string[] fields = part.GetProperty("kind").GetString() switch
        {
            "text" when role != "tool" => ["kind", "text"],
            "call" when role == "assistant" => ["kind", "callId", "name", "arguments"],
            "result" when role == "tool" => ["kind", "callId", "value"],
            "image" when role == "user" => ["kind", "data", "mediaType"],
            _ => throw ValueSchema.Error(
                "context.content",
                "Unsupported content for message role."
            )
        };
        if (!fields.ToHashSet(StringComparer.Ordinal).SetEquals(
            part.EnumerateObject().Select(p => p.Name)
        ))
            throw ValueSchema.Error("context.content", "Invalid content fields.");
    }

    private static void CheckContent(
        JsonElement part,
        HashSet<string> calls,
        HashSet<string> pending
    )
    {
        switch (part.GetProperty("kind").GetString())
        {
            case "call":
                string id = part.GetProperty("callId").GetString()!;
                if (string.IsNullOrWhiteSpace(id) ||
                    string.IsNullOrWhiteSpace(part.GetProperty("name").GetString()) ||
                    !calls.Add(id))
                    throw ValueSchema.Error(
                        "context.callId",
                        "Empty or duplicate call identity."
                    );
                pending.Add(id);
                break;
            case "result":
                if (!pending.Remove(part.GetProperty("callId").GetString()!))
                    throw ValueSchema.Error(
                        "context.callId",
                        "Result has no outstanding call."
                    );
                break;
            case "image":
                try { _ = Convert.FromBase64String(part.GetProperty("data").GetString()!); }
                catch (FormatException)
                {
                    throw ValueSchema.Error("context.data", "Expected base64 image bytes.");
                }
                break;
        }
    }
}
