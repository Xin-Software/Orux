using System.ClientModel.Primitives;
using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Workflows;
using Orux.Core;

namespace Orux.AI;

// The only Context/provider-message conversion boundary. No history, instructions,
// session identifiers, RawRepresentation or AdditionalProperties are inferred here.
/// <summary>Converts between workflow Context values and provider chat messages.</summary>
public static class ContextMessages
{
    /// <summary>Validates a Context value and reads its provider chat messages.</summary>
    public static IReadOnlyList<ChatMessage> Read(JsonElement value, bool forRequest = true)
    {
        ContextContract.Validate(value, allowPendingCalls: !forRequest);
        if (forRequest && value.GetProperty("messages").GetArrayLength() == 0)
            throw ValueSchema.Error("context", "A model request requires at least one message.");

        return value.GetProperty("messages")
            .EnumerateArray()
            .Select(
                message => new ChatMessage(
                    new ChatRole(message.GetProperty("role").GetString()!),
                    message.GetProperty("content").EnumerateArray().Select(ReadContent).ToList()
                )
            )
            .ToArray();
    }

    internal static List<ChatMessage> Request(string input, WorkflowRow row, List<AITool> tools)
    {
        JsonElement context = JsonSerializer.Deserialize<JsonElement>(input);
        List<ChatMessage> messages = Read(context).ToList();
        SkillLoading.AddTool(
            tools,
            SkillLoading.Prepare(row, messages, SkillLoading.FromContext(context))
        );
        return messages;
    }

    internal static ChatMessage? SkillResult(
        ActivityExecutionContext context,
        WorkflowRow row,
        FunctionCallContent call
    )
    {
        if (call.Name != SkillLoading.ToolName || row.SkillLoading == "alwaysInclude")
            return null;
        SkillDefinition[] skills = SkillLoading.FromContext(
            WorkflowValues.WorkingContext(context, row.Id)
        );
        if (skills.Length == 0)
            return null;
        string? name = call.Arguments?.TryGetValue("name", out object? arg) == true
            ? arg?.ToString() : null;
        string content = SkillLoading.Read(skills, name);
        return new(ChatRole.Tool, [new FunctionResultContent(call.CallId, content)]);
    }

    private static AIContent ReadContent(JsonElement part) =>
        part.GetProperty("kind").GetString() switch
        {
            "text" => new TextContent(part.GetProperty("text").GetString()),
            "call" => new FunctionCallContent(
                part.GetProperty("callId").GetString()!,
                part.GetProperty("name").GetString()!,
                part.GetProperty("arguments").Deserialize<Dictionary<string, object?>>()
            ),
            "result" => new FunctionResultContent(
                part.GetProperty("callId").GetString()!,
                part.GetProperty("value").Clone()
            ),
            "image" => new DataContent(
                Convert.FromBase64String(part.GetProperty("data").GetString()!),
                part.GetProperty("mediaType").GetString()!
            ),
            _ => throw new InvalidDataException("unsupported_context_content"),
        };

    /// <summary>Writes provider chat messages as a validated Context value.</summary>
    public static JsonElement Write(IEnumerable<ChatMessage> messages)
    {
        JsonElement value = Encode(messages);
        ContextContract.Validate(value);
        return value;
    }

    // Tool results may pair with calls in the prefix. Validate the combined
    // value at the native working slot, never the suffix in isolation.
    internal static JsonElement Append(JsonElement prefix, IEnumerable<ChatMessage> messages)
    {
        JsonElement suffix = Encode(messages);
        JsonElement combined = JsonSerializer.SerializeToElement(
            new
            {
                messages = prefix
                    .GetProperty("messages")
                    .EnumerateArray()
                    .Concat(suffix.GetProperty("messages").EnumerateArray()),
            }
        );
        return WithSkills(prefix, combined);
    }

    internal static JsonElement WithSkills(JsonElement source, JsonElement result) =>
        source.TryGetProperty("skills", out JsonElement skills)
            ? JsonSerializer.SerializeToElement(
                new { messages = result.GetProperty("messages"), skills }
            )
            : result;

    private static JsonElement Encode(IEnumerable<ChatMessage> messages)
    {
        ChatMessage[] source = messages.ToArray();
        if (source.Any(
            m => m.AuthorName != null
                || !PortableRaw(m.RawRepresentation)
                || m.AdditionalProperties is { Count: > 0 }
                || m.Contents.Any(
                    p => !PortableRaw(p.RawRepresentation)
                        || p.AdditionalProperties is { Count: > 0 }
                        || p.Annotations is { Count: > 0 }
                        || p is FunctionCallContent { InformationalOnly: true }
                            or FunctionCallContent { Exception: not null }
                )
        ))
            throw ValueSchema.Error(
                "context",
                "Unsupported provider metadata cannot be discarded from caller-owned Context."
            );

        return JsonSerializer.SerializeToElement(
            new
            {
                messages = source.Select(
                    message => new
                    {
                        role = message.Role.Value,
                        content = message.Contents.Select(WriteContent).ToArray(),
                    }
                    )
                    .ToArray(),
            }
        );
    }

    // The installed Chat Completions adapter uses these SDK objects as diagnostic
    // backing representations. Logical content is mapped explicitly; other adapters
    // must not silently lose an opaque protocol carrier at this boundary.
    internal static bool PortableRaw(object? value) => value switch
    {
        null or StatelessResponses.Receipt => true,
        OpenAI.Chat.ChatCompletion completion => PortableCompletion(
            JsonSerializer.Deserialize<JsonElement>(ModelReaderWriter.Write(completion).ToString())
        ),
        OpenAI.Chat.ChatToolCall call => PortableCall(
            JsonSerializer.Deserialize<JsonElement>(ModelReaderWriter.Write(call).ToString())
        ),
        OpenAI.Chat.ChatMessageContentPart part => Fields(
            JsonSerializer.Deserialize<JsonElement>(ModelReaderWriter.Write(part).ToString()),
            "type",
            "text"
        ),
        _ => false,
    };

    private static bool Fields(JsonElement value, params string[] allowed)
    {
        if (value.ValueKind != JsonValueKind.Object)
            return false;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        return value.EnumerateObject()
            .All(p => seen.Add(p.Name) && allowed.Contains(p.Name, StringComparer.Ordinal));
    }

    private static bool PortableCall(JsonElement value)
    {
        if (!Fields(value, "id", "type", "function")
            || !value.TryGetProperty("function", out JsonElement function)
        )
            return false;
        return Fields(function, "name", "arguments") && PortableArguments(function);
    }

    internal static bool PortableArguments(JsonElement function)
    {
        if (!function.TryGetProperty("arguments", out JsonElement arguments)
            || arguments.ValueKind != JsonValueKind.String)
            return false;

        try
        {
            JsonElement logical = JsonSerializer.Deserialize<JsonElement>(arguments.GetString()!);
            if (logical.ValueKind != JsonValueKind.Object)
                return false;

            // Inspect original arguments before the adapter's dictionary conversion
            // can collapse duplicate keys or normalize an invalid number.
            ValueSchema.ValidateLogicalJson(logical);
            return true;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            return false;
        }
    }

    private static bool PortableCompletion(JsonElement value)
    {
        // Audit the installed Chat Completions wire backing object as well as MEAI
        // content. Unknown vendor fields can carry required continuation state.
        if (!Fields(
            value,
            "id",
            "object",
            "created",
            "model",
            "choices",
            "usage",
            "system_fingerprint",
            "service_tier"
        )
            || !value.TryGetProperty("choices", out JsonElement choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() != 1)
            return false;

        JsonElement choice = choices[0];
        if (!Fields(choice, "index", "message", "finish_reason", "logprobs")
            || !choice.TryGetProperty("message", out JsonElement message)
            || !Fields(message, "role", "content", "tool_calls", "refusal", "annotations", "audio"))
            return false;

        return !message.TryGetProperty("tool_calls", out JsonElement calls)
            || calls.ValueKind == JsonValueKind.Null
            || calls.ValueKind == JsonValueKind.Array && calls.EnumerateArray().All(PortableCall);
    }

    private static object WriteContent(AIContent part) => part switch
    {
        TextContent text => new { kind = "text", text = text.Text },
        FunctionCallContent call => new
        {
            kind = "call",
            callId = call.CallId,
            name = call.Name,
            arguments = call.Arguments ?? new Dictionary<string, object?>(),
        },
        FunctionResultContent result => new
        {
            kind = "result",
            callId = result.CallId,
            value = result.Result,
        },
        DataContent data when data.MediaType is "image/png" or "image/jpeg" or "image/webp" => new
        {
            kind = "image",
            data = Convert.ToBase64String(data.Data.Span),
            mediaType = data.MediaType,
        },
        _ => throw ValueSchema.Error("context", "Unsupported provider content."),
    };
}
