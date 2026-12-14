using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using System.Text.Json;

var client = new Client();
int localCalls = 0;
const string schema = """{"type":"object","properties":{},"additionalProperties":false}""";
var agent = new HarnessAgent(
    client,
    new HarnessAgentOptions
    {
        DisableFileMemory = true,
        DisableWebSearch = true,
        DisableAgentSkillsProvider = true,
        DisableTodoProvider = true,
        DisableAgentModeProvider = true,
        DisableToolAutoApproval = true,
        DisableApprovalNotRequiredFunctionBypassing = false,
        DisableApprovalResponseBinding = true,
        // Keep compaction off while the probe checks the full session history.
#pragma warning disable MAAI001
        DisableCompaction = true,
#pragma warning restore MAAI001
        DisableOpenTelemetry = true,
        HarnessInstructions = "",
        ChatOptions = new()
        {
            Tools =
            [
                AIFunctionFactory.CreateDeclaration(
                    "external",
                    "durable child",
                    JsonSerializer.Deserialize<JsonElement>(schema),
                    null
                ),
                AIFunctionFactory.Create(
                    () =>
                    {
                        localCalls++;
                        return "local";
                    },
                    "local"
                )
            ]
        }
    }
);
AgentSession session = await agent.CreateSessionAsync();
AgentResponse response = await agent.RunAsync("start", session);
Console.WriteLine(
    JsonSerializer.Serialize(
        new
        {
            requests = client.Requests,
            calls = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<FunctionCallContent>()
                .Select(c => c.CallId)
                .ToArray(),
            localCalls,
            results = response.Messages
                .SelectMany(m => m.Contents)
                .OfType<FunctionResultContent>()
                .Select(r => r.CallId)
                .ToArray(),
            text = response.Text
        }
    )
);
JsonElement checkpoint = await agent.SerializeSessionAsync(session);
AgentSession restored = await agent.DeserializeSessionAsync(checkpoint);
await agent.RunAsync(
    new ChatMessage(
        ChatRole.Tool,
        [new FunctionResultContent("original", new { outcome = "accepted", value = "done" })]
    ),
    restored
);
Console.WriteLine(
    JsonSerializer.Serialize(new { requests = client.Requests, second = client.Second })
);

sealed class Client : IChatClient
{
    public int Requests;
    public string? Second;

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        Requests++;
        if (Requests > 3)
            throw new Exception("unexpected loop");

        if (Requests == 1)
            return Task.FromResult(
                new ChatResponse(
                    new ChatMessage(
                        ChatRole.Assistant,
                        [
                            new FunctionCallContent(
                                "original",
                                "external",
                                new Dictionary<string, object?>()
                            ),
                            new FunctionCallContent(
                                "local-id",
                                "local",
                                new Dictionary<string, object?>()
                            )
                        ]
                    )
                )
            );

        Second = JsonSerializer.Serialize(messages);
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "finished")));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    ) => throw new NotSupportedException();

    public object? GetService(Type type, object? key = null) => null;
    public void Dispose() { }
}
