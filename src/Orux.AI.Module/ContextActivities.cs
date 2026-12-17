using System.Text.Json;
using Elsa.Workflows;
using Microsoft.Extensions.AI;
using Orux.Core;
using Orux.Workflows;

namespace Orux.AI;

/// <summary>Defines the result schema shared by context-aware activities.</summary>
public static class ContextResults
{
    /// <summary>Gets the schema for a context and its model response.</summary>
    public static JsonElement Schema { get; } = JsonSerializer.SerializeToElement(
        new
        {
            type = "object",
            properties = new
            {
                context = ContextContract.Schema,
                response = new
                {
                    type = "object",
                    properties = new
                    {
                        messages = ContextContract.Structure.GetProperty("properties")
                            .GetProperty("messages"),
                        text = new { type = "string" },
                        finishReason = new { type = new[] { "string", "null" } },
                    },
                    required = new[] { "messages", "text", "finishReason" },
                    additionalProperties = false,
                },
            },
            required = new[] { "context", "response" },
            additionalProperties = false,
        }
    );
}

/// <summary>Creates a context containing an initial user message.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class CreateContext : DynamicModuleActivity
{
    /// <inheritdoc />
    public override ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        JsonElement value = JsonSerializer.Deserialize<JsonElement>(input);
        bool composed = value.ValueKind == JsonValueKind.Object;
        var messages = new List<ChatMessage>();
        if (composed && value.TryGetProperty("instructions", out JsonElement instructions))
            messages.Add(new(ChatRole.System, instructions.GetString()));
        JsonElement message = composed ? value.GetProperty("message") : value;
        messages.Add(new(ChatRole.User, message.GetString()));
        JsonElement result = ContextMessages.Write(messages);
        if (composed)
            result = ContextMessages.WithSkills(value, result);
        return ValueTask.FromResult((result.GetRawText(), "done"));
    }
}

/// <summary>Appends messages to an existing context.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class AppendContext : DynamicModuleActivity
{
    /// <summary>Gets the schema for the activity input.</summary>
    public static JsonElement InputSchema { get; } = JsonSerializer.SerializeToElement(
        new
        {
            type = "object",
            properties = new
            {
                context = ContextContract.Schema,
                messages = ContextContract
                        .Structure.GetProperty("properties")
                        .GetProperty("messages"),
            },
            required = new[] { "context", "messages" },
            additionalProperties = false,
        }
    );

    /// <inheritdoc />
    public override ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        JsonElement value = JsonSerializer.Deserialize<JsonElement>(input);
        JsonElement merged = JsonSerializer.SerializeToElement(
            new
            {
                messages = value
                    .GetProperty("context")
                    .GetProperty("messages")
                    .EnumerateArray()
                    .Concat(value.GetProperty("messages").EnumerateArray())
                    .ToArray(),
            }
        );
        merged = ContextMessages.WithSkills(value.GetProperty("context"), merged);
        ContextContract.Validate(merged);
        return ValueTask.FromResult((merged.GetRawText(), "done"));
    }
}

/// <summary>Selects an ordered subset of messages from an existing context.</summary>
[Elsa.Workflows.Attributes.Activity("Orux")]
public sealed class SelectContext : DynamicModuleActivity
{
    /// <summary>Gets the schema for the activity input.</summary>
    public static JsonElement InputSchema { get; } = JsonSerializer.SerializeToElement(
        new
        {
            type = "object",
            properties = new
            {
                context = ContextContract.Schema,
                indices = new
                {
                    type = "array",
                    maxItems = ContextContract.MaximumMessages,
                    items = new
                    {
                        type = "integer",
                        minimum = 0,
                        maximum = ContextContract.MaximumMessages - 1,
                    },
                },
            },
            required = new[] { "context", "indices" },
            additionalProperties = false,
        }
    );

    /// <inheritdoc />
    public override ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    )
    {
        JsonElement value = JsonSerializer.Deserialize<JsonElement>(input);
        JsonElement[] messages = value.GetProperty("context").GetProperty("messages")
            .EnumerateArray().ToArray();
        int[] indices = value.GetProperty("indices").EnumerateArray()
            .Select(i => i.GetInt32()).ToArray();
        if (indices.Any(i => i >= messages.Length)
            || !indices.SequenceEqual(indices.Distinct().Order()))
            throw ValueSchema.Error(
                "indices",
                "Select existing message indices in their original order, without duplicates."
            );
        JsonElement result = JsonSerializer.SerializeToElement(
            new { messages = indices.Select(i => messages[i]).ToArray() }
        );
        result = ContextMessages.WithSkills(value.GetProperty("context"), result);
        ContextContract.Validate(result);
        return ValueTask.FromResult((result.GetRawText(), "done"));
    }
}
