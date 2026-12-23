using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace Orux.AI;

internal sealed class StatelessResponses(IChatClient inner) : DelegatingChatClient(inner)
{
    private static ChatOptions Options(ChatOptions? options)
    {
        ChatOptions copy = options?.Clone() ?? new ChatOptions();
#pragma warning disable OPENAI001
        copy.RawRepresentationFactory = _ => new CreateResponseOptions { StoredOutputEnabled = false };
#pragma warning restore OPENAI001
        return copy;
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
        return response;
    }

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => base.GetStreamingResponseAsync(messages, Options(options), cancellationToken);
}
