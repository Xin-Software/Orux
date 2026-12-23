using Microsoft.Extensions.AI;
using OpenAI.Responses;

namespace Orux.AI;

internal sealed class StatelessResponses(IChatClient inner) : DelegatingChatClient(inner)
{
    private static ChatOptions Options(ChatOptions? options)
    {
        ChatOptions prepared = options?.Clone() ?? new ChatOptions();
        prepared.RawRepresentationFactory = _ => new CreateResponseOptions
        {
            StoredOutputEnabled = false,
        };
        return prepared;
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
