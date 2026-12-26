using System.ClientModel.Primitives;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace Orux.AI;

internal sealed class StatelessResponses(IChatClient inner) : DelegatingChatClient(inner)
{
    internal sealed record Receipt(JsonElement Usage, string? Rejection);

    private static BinaryData? Wire(object? value)
    {
#pragma warning disable OPENAI001
        return value is ResponseResult r ? ModelReaderWriter.Write(r) : null;
#pragma warning restore OPENAI001
    }

    // Stateless history deliberately excludes all reasoning, including encrypted items.
    private static string? Reject(JsonElement item) => item.GetProperty("type").GetString() switch
    {
        "reasoning" => null,
        "message" => item.GetProperty("content").EnumerateArray().All(
            part =>
                 part.GetProperty("type").GetString() == "output_text") ? null
                     : "unsupported_response_content",
        "function_call" => ContextMessages.PortableArguments(item)
            ? null : "invalid_response_arguments",
        _ => "unsupported_response_item",
    };

    private static string? Validate(JsonElement root)
    {
        if (root.GetProperty("status").GetString() != "completed")
            return "incomplete_completion";
        foreach (JsonElement item in root.GetProperty("output").EnumerateArray())
        {
            if (Reject(item) is { } rejection)
                return rejection;
        }
        return null;
    }

    // Reasoning items can carry response-local IDs. Never replay them as local dialogue.
    private static void KeepDialogue(ChatResponse response)
    {
        foreach (ChatMessage message in response.Messages.ToArray())
        {
            message.RawRepresentation = null;
            foreach (AIContent part in message.Contents.ToArray())
            {
                if (part is TextReasoningContent)
                    message.Contents.Remove(part);
                else
                    part.RawRepresentation = null;
            }
            if (message.Contents.Count == 0)
                response.Messages.Remove(message);
        }
    }

    private static ChatOptions Options(ChatOptions? options)
    {
        ChatOptions c = options?.Clone() ?? new ChatOptions();
#pragma warning disable OPENAI001
        c.RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false };
#pragma warning restore OPENAI001
        return c;
    }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ChatResponse response = await base.GetResponseAsync(
            messages,
            Options(options),
            cancellationToken);
        if (Wire(response.RawRepresentation) is { } wire)
        {
            using var data = JsonDocument.Parse(wire.ToMemory());
            JsonElement root = data.RootElement;
            root.TryGetProperty("usage", out JsonElement usage);
            string? rejection = Validate(root);
            response.RawRepresentation = new Receipt(usage.Clone(), rejection);
            if (rejection == null)
                KeepDialogue(response);
        }
        return response;
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) =>
             base.GetStreamingResponseAsync(messages, Options(options), cancellationToken);
}
