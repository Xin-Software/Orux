using System.ClientModel.Primitives;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.AI;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies validation and round-tripping for portable workflow context.</summary>
public class ContextTests
{
    private static JsonElement Json(string value) => JsonSerializer.Deserialize<JsonElement>(value);

    /// <summary>Checks that duplicate or malformed context fields are rejected.</summary>
    [Theory]
    [InlineData("{\"messages\":[],\"messages\":[]}")]
    [InlineData(
        "{\"messages\":[{\"role\":\"user\",\"role\":\"user\",\"content\":[{\"kind\":\"text\"," +
        "\"text\":\"x\"}]}]}"
    )]
    [InlineData(
        "{\"messages\":[{\"role\":\"user\",\"content\":[{\"kind\":\"text\",\"text\":\"x\"," +
        "\"text\":\"y\"}]}]}"
    )]
    [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":[]}]}")]
    [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":[{\"kind\":\"text\"}]}]}")]
    [InlineData(
        "{\"messages\":[{\"role\":\"user\",\"content\":[{\"kind\":\"text\",\"text\":null}]}]}"
    )]
    public void DuplicateAndMalformedContextFieldsAreRejected(string value) =>
        Assert.Throws<InvalidDataException>(() => ContextContract.Validate(Json(value)));

    /// <summary>Checks that tool arguments and results share the context JSON limits.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToolPayloadsUseSharedLogicalJsonLimits(bool arguments)
    {
        string Wrap(string value) => arguments
            ? "{\"messages\":[{\"role\":\"assistant\",\"content\":[{\"kind\":\"call\"," +
                "\"callId\":\"a\",\"name\":\"tool\",\"arguments\":" + value + "}]}]}"
            : "{\"messages\":[{\"role\":\"assistant\",\"content\":[{\"kind\":\"call\"," +
                "\"callId\":\"a\",\"name\":\"tool\",\"arguments\":{}}]},{\"role\":\"tool\"," +
                "\"content\":[{\"kind\":\"result\",\"callId\":\"a\",\"value\":" + value + "}]}]}";
        ContextContract.Validate(Json(Wrap("{\"values\":[null,0,false,\"\",{}]}")));
        foreach (string invalid in new[] {
            "{\"a\":0,\"a\":1}",
            "{\"nested\":{\"a\":0,\"a\":1}}",
            "{\"items\":[" + string.Join(",", Enumerable.Repeat("0", 257)) + "]}",
            "{\"nested\":" + new string('[', 14) + "0" + new string(']', 14) + "}",
            "{" + string.Join(",", Enumerable.Range(0, 65).Select(i => "\"p" + i + "\":0")) + "}" })
            Assert.Throws<InvalidDataException>(
                () => ContextContract.Validate(
                Json(
                Wrap(
                invalid
            )
            )
            )
            );
    }

    /// <summary>Checks duplicate keys in raw provider arguments.</summary>
    [Theory]
    [InlineData("{\"x\":1,\"x\":2}")]
    [InlineData("{\"x\":[{\"a\":0,\"a\":1}]}")]
    public void ProviderRawArgumentsCannotHideDuplicateProperties(string arguments)
    {
        OpenAI.Chat.ChatToolCall? raw = ModelReaderWriter.Read<OpenAI.Chat.ChatToolCall>(
            BinaryData.FromObjectAsJson(
                new { id = "c", type = "function", function = new { name = "tool", arguments } }
            )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            "answer"
        ) { RawRepresentation = raw }]
        )
        );
    }

    /// <summary>Checks that unmapped provider fields cause validation to fail.</summary>
    [Theory]
    [InlineData("{\"role\":\"assistant\",\"content\":\"ok\",\"reasoning_content\":\"opaque\"}")]
    [InlineData("{\"role\":\"assistant\",\"content\":\"ok\",\"continuation\":\"opaque\"}")]
    public void UnmappedProviderMessageFieldsAreRejected(string message)
    {
        OpenAI.Chat.ChatCompletion? raw =
            ModelReaderWriter.Read<OpenAI.Chat.ChatCompletion>(
            BinaryData.FromObjectAsJson(
                new
                {
                    id = "r",
                    created = 1700000000,
                    model = "fixture",
                    choices = new[]
                    {
                        new { index = 0, finish_reason = "stop", message = Json(message) }
                    }
                }
            )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            "answer"
        ) { RawRepresentation = raw }]
        )
        );
    }

    /// <summary>Checks the validation error type for malformed content.</summary>
    [Theory]
    [InlineData("{\"kind\":\"call\",\"callId\":\"a\",\"name\":\"t\",\"arguments\":null}")]
    [InlineData("{\"kind\":\"call\",\"callId\":\"a\",\"name\":\"t\",\"arguments\":[]}")]
    [InlineData("{\"kind\":\"call\",\"callId\":null,\"name\":\"t\",\"arguments\":{}}")]
    [InlineData("{\"kind\":\"call\",\"callId\":\"a\",\"name\":0,\"arguments\":{}}")]
    [InlineData(
        "{\"kind\":\"call\",\"callId\":\"a\",\"name\":\"t\",\"arguments\":{},\"authority\":true}"
    )]
    [InlineData("{\"kind\":\"reasoning\",\"text\":\"opaque\"}")]
    public void MalformedContentDoesNotEscapeAsClrConversionErrors(string part) =>
        Assert.Throws<InvalidDataException>(
            () => ContextContract.Validate(
            Json(
            "{\"messages\":[{\"role\":\"assistant\",\"content\":[" + part + "]}]}"
        )
        )
        );

    /// <summary>Checks where empty context is accepted.</summary>
    [Fact]
    public void EmptyContextIsDataButNotAProviderRequest()
    {
        JsonElement empty = Json("{\"messages\":[]}");
        ContextContract.Validate(empty);
        Assert.Empty(ContextMessages.Read(empty, forRequest: false));
        Assert.Throws<InvalidDataException>(() => ContextMessages.Read(empty));
    }

    /// <summary>Checks that unsupported provider message data is reported.</summary>
    [Fact]
    public void OpaqueProviderCarriersAndNamedMessagesCannotBeSilentlyDiscarded()
    {
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            "answer"
        ) { RawRepresentation = new { continuation = "opaque" } }]
        )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            "answer"
        ) { AuthorName = "hidden" }]
        )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            [new TextContent(
            "answer"
        ) { RawRepresentation = new { continuation = "opaque" } }]
        )]
        )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            [new TextReasoningContent(
            "private protocol"
        )]
        )]
        )
        );
    }

    /// <summary>Checks indexed inspection of present and missing messages.</summary>
    [Fact]
    public void ExplicitIndexedAccessSupportsMessageInspectionWithoutAssumingPresence()
    {
        ValueSchema schema = ValueSchema.Compile(ContextContract.Schema).Property("messages")!;
        Assert.Null(schema.Property("0"));
        Assert.Equal("object", schema.Property("0", guaranteed: false)!.Type);
        Assert.Null(schema.Property("01", guaranteed: false));
        JsonElement messages = ContextMessages.Write(
            [new(
            ChatRole.User,
            "hello"
        )]
        ).GetProperty(
            "messages"
        );
        JsonElement first = new ValueBinding(
            "require",
            Source: "messages",
            Property: "0"
        ).Resolve(
            _ => messages
        );
        Assert.Equal("user", first.GetProperty("role").GetString());
        JsonElement fallback = new ValueBinding(
            "coalesce",
            Source: "messages",
            Property: "1",
            Fallback: new(
            "literal",
            Json(
            "null"
        )
        )
        ).Resolve(
            _ => messages
        );
        Assert.Equal(JsonValueKind.Null, fallback.ValueKind);
        Assert.Throws<InvalidDataException>(
            () => new ValueBinding(
            "require",
            Source: "messages",
            Property: "1"
        ).Resolve(
            _ => messages
        )
        );
    }

    /// <summary>Checks the declared context type and its inspectable properties.</summary>
    [Fact]
    public void ContextIsADeclaredTypeWithInspectableProperties()
    {
        ValueSchema schema = ValueSchema.Compile(ContextContract.Schema);
        Assert.Equal("context", schema.Type);
        Assert.Equal("array", schema.Property("messages")!.Type);
        Assert.False(schema.AssignableTo(ValueSchema.Compile(Json("{\"type\":\"object\"}"))));
        Assert.False(ValueSchema.Compile(Json("{\"type\":\"string\"}")).AssignableTo(schema));
        schema.Validate(Json("{\"messages\":[]}"));
        Assert.Throws<InvalidDataException>(() => schema.Validate(Json("null")));
    }

    /// <summary>Checks that structured context round-trips without changing data.</summary>
    [Fact]
    public void StructuredMessagesRoundTripWithoutChangingLogicalResults()
    {
        var messages = new ChatMessage[]
        {
            new(ChatRole.System, "explicit instructions"), new(ChatRole.User, "question"),
            new(
                ChatRole.Assistant,
                [new FunctionCallContent(
                "one",
                "lookup",
                new Dictionary<string, object?> { [
                "n"
            ] = 0 }
            )]
            ),
            new(
                ChatRole.Tool,
                [new FunctionResultContent(
                "one",
                Json(
                "{\"accepted\":false,\"value\":null}"
            )
            )]
            ),
            new(ChatRole.Assistant, "answer")
        };
        JsonElement context = ContextMessages.Write(messages);
        IReadOnlyList<ChatMessage> restored = ContextMessages.Read(context);
        Assert.Equal(messages.Select(m => m.Role), restored.Select(m => m.Role));
        JsonElement result = Assert.IsType<JsonElement>(
            Assert.IsType<FunctionResultContent>(
            restored[
            3
        ].Contents[
            0
        ]
        ).Result
        );
        Assert.False(result.GetProperty("accepted").GetBoolean());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("value").ValueKind);
        Assert.True(JsonElement.DeepEquals(context, ContextMessages.Write(restored)));
    }

    /// <summary>Checks that invalid context examples fail validation.</summary>
    [Theory]
    [InlineData(
        "{\"messages\":[{\"role\":\"tool\",\"content\":[{\"kind\":\"result\",\"callId\":" +
        "\"absent\",\"value\":null}]}]}"
    )]
    [InlineData(
        "{\"messages\":[{\"role\":\"user\",\"content\":[{\"kind\":\"call\",\"callId\":\"x\"," +
        "\"name\":\"x\",\"arguments\":{}}]}]}"
    )]
    [InlineData("{\"messages\":[],\"conversationId\":\"fabricated\"}")]
    [InlineData(
        "{\"messages\":[{\"role\":\"developer\",\"content\":[{\"kind\":\"text\",\"text\":" +
        "\"hidden\"}]}]}"
    )]
    [InlineData(
        "{\"messages\":[{\"role\":\"user\",\"content\":[{\"kind\":\"image\",\"data\":" +
        "\"not base64\",\"mediaType\":\"image/png\"}]}]}"
    )]
    public void InvalidContextIsRejected(
        string value
    ) => Assert.Throws<InvalidDataException>(
        () => ContextMessages.Read(
        Json(
        value
    )
    )
    );

    /// <summary>Checks where context with pending calls is accepted.</summary>
    [Fact]
    public void PendingCallsCanBeReturnedButCannotBeSubmittedAsACompleteRequest()
    {
        JsonElement context = ContextMessages.Write(
            [new(
            ChatRole.Assistant,
            [new FunctionCallContent(
            "x",
            "lookup"
        )]
        )]
        );
        ValueSchema.Compile(ContextContract.Schema).Validate(context);
        Assert.Throws<InvalidDataException>(() => ContextMessages.Read(context));
        Assert.Single(ContextMessages.Read(context, forRequest: false));
    }

    /// <summary>Checks result matching for multiple calls.</summary>
    [Fact]
    public void MultipleCallsRequireExactlyTheirCorrespondingResults()
    {
        ChatMessage calls = new(
            ChatRole.Assistant,
            [new FunctionCallContent(
            "a",
            "one"
        ), new FunctionCallContent(
            "b",
            "two"
        )]
        );
        ChatMessage results = new(
            ChatRole.Tool,
            [new FunctionResultContent(
            "b",
            0
        ), new FunctionResultContent(
            "a",
            false
        )]
        );
        Assert.Equal(2, ContextMessages.Read(ContextMessages.Write([calls, results])).Count);
        Assert.Throws<InvalidDataException>(() => ContextMessages.Write([calls, results, results]));
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            [calls, new(
            ChatRole.User,
            "skipped results"
        )]
        )
        );
    }

    /// <summary>Checks that the context budget leaves ordinary value limits intact.</summary>
    [Fact]
    public void ContextBudgetIsExplicitAndDoesNotExpandOrdinaryValues()
    {
        JsonElement context = ContextMessages.Write(
            Enumerable.Range(
            0,
            8
        ).Select(
            _ => new ChatMessage(
            ChatRole.User,
            new string(
            'x',
            4096
        )
        )
        )
        );
        ValueSchema.Compile(ContextContract.Schema).Validate(context);
        Assert.Throws<InvalidDataException>(
            () => ValueSchema.Compile(
            Json(
            "{\"type\":\"object\"}"
        )
        ).Validate(
            context
        )
        );
        Assert.Throws<InvalidDataException>(
            () => ContextMessages.Write(
            Enumerable.Range(
            0,
            20
        ).Select(
            _ => new ChatMessage(
            ChatRole.User,
            new string(
            'x',
            4096
        )
        )
        )
        )
        );
    }

    /// <summary>Checks the distinction between operation cases and context data.</summary>
    [Fact]
    public void OperationalCasesRemainDistinctFromContextData()
    {
        JsonElement context = ContextMessages.Write(
            [new(
            ChatRole.User,
            "{\"code\":\"failed\",\"message\":\"ordinary text\"}"
        )]
        );
        OperationalValue<JsonElement> operation = new Successful<JsonElement>(context);
        OperationalValue<JsonElement> restored =
            JsonSerializer.Deserialize<OperationalValue<JsonElement>>(
            JsonSerializer.Serialize(
            operation
        )
        );
        Successful<JsonElement> value = Assert.IsType<Successful<JsonElement>>(restored.Value);
        Assert.True(JsonElement.DeepEquals(context, value.Value));
    }
}
