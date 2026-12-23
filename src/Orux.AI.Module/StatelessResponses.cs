using System.ClientModel.Primitives;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace Orux.AI;

internal sealed class StatelessResponses(IChatClient inner) : DelegatingChatClient(inner)
{
    internal sealed record Receipt(JsonElement Usage);

    private static BinaryData? Wire(object? value)
    {
#pragma warning disable OPENAI001
        return value is ResponseResult r ? ModelReaderWriter.Write(r) : null;
#pragma warning restore OPENAI001
    }

    private static bool Portable(JsonElement item) => item.GetProperty("type").GetString() switch
    {
        "reasoning" => !item.TryGetProperty("encrypted_content", out JsonElement encrypted)
            || encrypted.ValueKind == JsonValueKind.Null,
        "message" => item.GetProperty("content").EnumerateArray().All(
            part => part.GetProperty("type").GetString() == "output_text"
        ),
        "function_call" => ContextMessages.PortableArguments(item),
        _ => false,
    };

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
        CancellationToken cancellationToken = default
    )
    {
        ChatResponse response = await base.GetResponseAsync(
            messages,
            Options(options),
            cancellationToken
        );
        if (Wire(response.RawRepresentation) is { } wire)
        {
            using var data = JsonDocument.Parse(wire.ToMemory());
            JsonElement root = data.RootElement;
            if (root.GetProperty("status").GetString() != "completed")
                response.FinishReason ??= ChatFinishReason.Length;
            else if (root.GetProperty("output").EnumerateArray().All(Portable))
            {
                root.TryGetProperty("usage", out JsonElement usage);
                response.RawRepresentation = new Receipt(usage.Clone());
                KeepDialogue(response);
            }
        }
        return response;
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => base.GetStreamingResponseAsync(messages, Options(options), cancellationToken);
}
