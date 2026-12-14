using Elsa.Extensions;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Orux.Core;
using Xunit;
using Elsa.Features.Services;

namespace Orux.Tests;

/// <summary>Verifies how workflow bindings transport successful and unsuccessful values.</summary>
public sealed class OperationalValueTests
{
    private static T RoundTrip<T>(
        T value
    ) => JsonSerializer.Deserialize<T>(
        JsonSerializer.Serialize(
        value,
        WorkflowDesign.Json
    ),
        WorkflowDesign.Json
    )!;

    /// <summary>Checks that successful values round-trip as the original JSON value.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData("\"\"")]
    [InlineData("\"{\\\"code\\\":\\\"failure\\\"}\"")]
    [InlineData("[1,true,null]")]
    [InlineData("{\"code\":\"tool_failed\",\"message\":\"Application value\"}")]
    public void SuccessfulJsonValuesKeepTheirLogicalValue(string json)
    {
        OperationalValue<JsonElement> value = new Successful<JsonElement>(
            JsonSerializer.Deserialize<JsonElement>(
            json
        )
        );
        OperationalValue<JsonElement> restored = RoundTrip(value);
        Assert.True(restored is Successful<JsonElement>);
        Assert.True(
            JsonElement.DeepEquals(
            JsonSerializer.Deserialize<JsonElement>(
            json
        ),
            ((Successful<JsonElement>)restored.Value!).Value
        )
        );
    }

    /// <summary>Distinguishes failure-shaped JSON data from operational failure.</summary>
    [Fact]
    public void SuccessfulFailureAndOperationalFailureAreDifferentCases()
    {
        var failure = new OperationalFailure("original", "Safe message", new("run", "visit"));
        OperationalValue<OperationalFailure> success = new Successful<OperationalFailure>(failure);
        OperationalValue<OperationalFailure> failed = failure;
        Assert.True(RoundTrip(success) is Successful<OperationalFailure>);
        Assert.Equal(failure, Assert.IsType<OperationalFailure>(RoundTrip(failed).Value));
        Assert.NotEqual(JsonSerializer.Serialize(success), JsonSerializer.Serialize(failed));
        OperationalValue<string?> nullable = new Successful<string?>(null);
        Assert.Null(Assert.IsType<Successful<string?>>(RoundTrip(nullable).Value).Value);
    }

    /// <summary>Checks that cancellation retains its source and evidence.</summary>
    [Fact]
    public void CancellationRetainsSourceAndEvidence()
    {
        var cancellation = new OperationalCancelled("race", new("run", "visit"));
        OperationalValue<int> value = cancellation;
        Assert.Equal(cancellation, Assert.IsType<OperationalCancelled>(RoundTrip(value).Value));
    }

    /// <summary>Rejects malformed envelopes for internal operational values.</summary>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"version\":2,\"case\":\"success\",\"payload\":0}")]
    [InlineData("{\"version\":1,\"case\":\"unknown\",\"payload\":0}")]
    [InlineData("{\"version\":1,\"case\":\"success\",\"case\":\"failure\",\"payload\":0}")]
    [InlineData("{\"version\":1,\"case\":\"failure\",\"payload\":null}")]
    [InlineData("{\"version\":1,\"case\":\"failure\",\"payload\":{}}")]
    [InlineData("{\"version\":1,\"case\":\"cancelled\",\"payload\":{}}")]
    public void InvalidInternalEnvelopesCannotBecomeSuccessfulValues(string json) =>
        Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize<OperationalValue<int>>(
            json,
            WorkflowDesign.Json
        )
        );

    /// <summary>Distinguishes a missing value from successful null or zero values.</summary>
    [Fact]
    public void DefaultUnionIsMissingNotSuccessfulNullOrZero() =>
        Assert.Throws<JsonException>(
            () => JsonSerializer.Serialize(
            default(OperationalValue<int>)
        )
        );

    /// <summary>
    /// Checks that unsuccessful inputs retain their evidence and bypass execution.
    /// </summary>
    [Fact]
    public async Task FailureAndCancellationBypassLogicAndPreserveOriginalEvidence()
    {
        var failure = new OperationalFailure("conversion", "Cannot convert", new("run", "visit"));
        OperationalValue<int> failed = failure;
        static ValueTask<OperationalValue<string>> Forbidden(
            int _
        ) => throw new Exception(
            "Must not dispatch"
        );
        OperationalValue<string> first = await FunctionalBinding.Bind(failed, Forbidden);
        OperationalValue<bool> second = await FunctionalBinding.Bind<string, bool>(
            first,
            _ => throw new Exception(
            "Must not dispatch"
        )
        );
        Assert.Same(failure, second.Value);
        var cancellation = new OperationalCancelled("source", new("run", "visit"));
        OperationalValue<string> cancelled = await FunctionalBinding.Bind<int, string>(
            cancellation,
            Forbidden,
            _ => throw new Exception(
            "Cannot recover cancellation"
        )
        );
        Assert.Same(cancellation, cancelled.Value);
    }

    /// <summary>Allows explicit recovery to succeed and verifies that faults propagate.</summary>
    [Fact]
    public async Task ExplicitRecoveryCanReturnSuccessAndFaultsAreNotSwallowed()
    {
        OperationalValue<int> failed = new OperationalFailure("failed", "Safe message");
        OperationalValue<string> recovered = await FunctionalBinding.Bind<int, string>(
            failed,
            _ => throw new Exception(),
            _ => ValueTask.FromResult<OperationalValue<string>>(
                new Successful<string>(
                "recovered"
            )
            )
        );
        Assert.Equal("recovered", Assert.IsType<Successful<string>>(recovered.Value).Value);
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await FunctionalBinding.Bind<int, string>(
            new Successful<int>(0),
            _ => throw new InvalidOperationException("integrity fault")
        )
        );
    }
    /// <summary>
    /// Verifies deterministic resolution and preserves unsuccessful contributions.
    /// </summary>
    [Fact]
    public void MultipleInputsAreDeterministicAndRetainEveryUnsuccessfulContribution()
    {
        var first = new OperationalFailure("first", "First", new("run", "a"));
        var second = new OperationalFailure("second", "Second", new("run", "b"));
        var cancelled = new OperationalCancelled("source", new("run", "c"));
        OperationalInput[] inputs = [new(
            "b",
            true,
            second
        ), new(
            "a",
            true,
            first
        ), new(
            "c",
            true,
            cancelled
        )];
        foreach (OperationalInput[]? ordered in new[] { inputs, inputs.Reverse().ToArray() })
        {
            BoundInputs result = FunctionalInputs.Resolve(ordered);
            Assert.Same(first, result.Value.Value);
            Assert.Equal(new[] { "a", "b", "c" }, result.Contributions.Select(input => input.Id));
        }
        Assert.Same(first, FunctionalInputs.Resolve(inputs.Take(2)).Value.Value);
    }

    /// <summary>
    /// Checks that optional inputs distinguish absence from null and default values.
    /// </summary>
    [Fact]
    public void MissingOptionalInputIsOmittedButNullAndDefaultValuesArePresent()
    {
        OperationalInput[] inputs = [new("absent", false, null),
            new(
                "null",
                true,
                new Successful<JsonElement>(
                JsonSerializer.SerializeToElement<object?>(
                null
            )
            )
            ),
            new("zero", true, new Successful<JsonElement>(JsonSerializer.SerializeToElement(0))),
            new(
                "false",
                true,
                new Successful<JsonElement>(
                JsonSerializer.SerializeToElement(
                false
            )
            )
            )];
        BoundInputs result = FunctionalInputs.Resolve(inputs);
        Successful<IReadOnlyDictionary<string, JsonElement>> success =
            Assert.IsType<Successful<IReadOnlyDictionary<string, JsonElement>>>(result.Value.Value);
        IReadOnlyDictionary<string, JsonElement> values = success.Value;
        Assert.False(values.ContainsKey("absent"));
        Assert.Equal(JsonValueKind.Null, values["null"].ValueKind);
        Assert.Equal(0, values["zero"].GetInt32());
        Assert.False(values["false"].GetBoolean());
        Assert.Throws<InvalidDataException>(
            () => FunctionalInputs.Resolve(
            [new(
            "required",
            true,
            null
        )]
        )
        );
        Assert.Throws<InvalidDataException>(
            () => FunctionalInputs.Resolve(
            [new(
            "unset",
            false,
            default(OperationalValue<JsonElement>)
        )]
        )
        );
    }

    /// <summary>Propagates failures through property bindings before property access.</summary>
    [Theory]
    [InlineData("safe")]
    [InlineData("has")]
    [InlineData("require")]
    [InlineData("optional")]
    [InlineData("coalesce")]
    public void PropertyBindingsPropagateFailuresWithoutPropertyAccessOrFallback(string kind)
    {
        var failure = new OperationalFailure("original", "Original message", new("run", "visit"));
        var binding = new ValueBinding(
            kind,
            Source: "upstream",
            Property: "missing",
            Fallback: kind == "coalesce" ? new("reference", Source: "fallback") : null
        );
        OperationalValue<JsonElement> result = binding.ResolveOperational(
            key => key == "upstream" ? failure : throw new Exception(
            "Fallback must not recover failure"
        )
        );
        Assert.Same(failure, result.Value);
    }

    /// <summary>Propagates operational cases directly through composite bindings.</summary>
    [Fact]
    public void CompositeBindingsPropagateOperationalCasesInsteadOfSerialisingThem()
    {
        var failure = new OperationalFailure("original", "Original message");
        var cancelled = new OperationalCancelled("source", new("run", "visit"));
        var objectBinding = new ValueBinding(
            "object",
            Properties: new()
            {
                ["b"] = new("reference", Source: "failure"),
                ["a"] = new("reference", Source: "cancelled")
            }
        );
        OperationalValue<JsonElement> result = objectBinding.ResolveOperational(
            key => key == "failure" ? failure : cancelled
        );
        Assert.Same(failure, result.Value);
        var template = new ValueBinding(
            "template",
            JsonSerializer.SerializeToElement(
            "Value: {{upstream}}"
        )
        );
        Assert.Same(failure, template.ResolveOperational(_ => failure).Value);
        var convert = new ValueBinding(
            "convert",
            From: new(
            "reference",
            Source: "upstream"
        ),
            To: "integer"
        );
        Assert.Same(failure, convert.ResolveOperational(_ => failure).Value);
        var array = new ValueBinding("array", Items: [new("reference", Source: "upstream")]);
        Assert.Same(cancelled, array.ResolveOperational(_ => cancelled).Value);
    }

    /// <summary>Checks when coalescing evaluates its fallback binding.</summary>
    [Fact]
    public void CoalesceOnlyEvaluatesFallbackForMissingOrNullSuccessfulValues()
    {
        var binding = new ValueBinding(
            "coalesce",
            Source: "parent",
            Property: "value",
            Fallback: new(
            "reference",
            Source: "fallback"
        )
        );
        OperationalValue<JsonElement> value = binding.ResolveOperational(
            key => key == "parent"
            ? new Successful<JsonElement>(JsonSerializer.Deserialize<JsonElement>("{\"value\":0}"))
            : throw new Exception("Unused fallback")
        );
        Assert.Equal(0, Assert.IsType<Successful<JsonElement>>(value.Value).Value.GetInt32());
        var failure = new OperationalFailure("fallback", "Fallback failed");
        Assert.Same(
            failure,
            binding.ResolveOperational(
            key => key == "parent"
            ? new Successful<JsonElement>(
                JsonSerializer.Deserialize<JsonElement>(
                "{}"
            )
            ) : failure
        ).Value
        );
    }

    /// <summary>Preserves operational case tags when restoring a native Elsa checkpoint.</summary>
    [Fact]
    public void NativeElsaPayloadSerializerRetainsInternalCaseDiscrimination()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        IModule module = services.CreateModule();
        module.UseWorkflows();
        module.Apply();
        using ServiceProvider provider = services.BuildServiceProvider();
        IPayloadSerializer serializer = provider.GetRequiredService<IPayloadSerializer>();
        OperationalValue<JsonElement>[] cases = [
            new Successful<JsonElement>(JsonSerializer.Deserialize<JsonElement>("null")),
            new Successful<JsonElement>(
                JsonSerializer.Deserialize<JsonElement>(
                "{\"code\":\"application\",\"message\":\"Not an operational failure\"}"
            )
            ),
            new OperationalFailure("failure", "Safe message", new("run", "visit")),
            new OperationalCancelled("source", new("run", "visit"))];
        foreach (OperationalValue<JsonElement> value in cases)
        {
            // String-valued native checkpoint properties are the currently qualified store.
            string checkpoint = JsonSerializer.Serialize(
                new Dictionary<string, OperationalValue<JsonElement>>
                {
                    [
                "port"
            ] = value
                },
                WorkflowDesign.Json
            );
            string restoredCheckpoint = serializer.Deserialize<string>(
                serializer.Serialize(
                checkpoint
            )
            );
            Dictionary<string, OperationalValue<JsonElement>> restoredValues =
                JsonSerializer.Deserialize<Dictionary<string, OperationalValue<JsonElement>>>(
                    restoredCheckpoint,
                    WorkflowDesign.Json
                )!;
            OperationalValue<JsonElement> restored = restoredValues["port"];
            Assert.Equal(value.Value!.GetType(), restored.Value!.GetType());
            Assert.Equal(
                checkpoint,
                JsonSerializer.Serialize(
                new Dictionary<string, OperationalValue<JsonElement>>
                {
                    [
                "port"
            ] = restored
                },
                WorkflowDesign.Json
            )
            );
        }
    }

    /// <summary>
    /// Checks that property references propagate failures before schema validation.
    /// </summary>
    [Fact]
    public void TypedPropertyReferencePropagatesOperationalCasesBeforeSchemaValidation()
    {
        JsonElement schema = JsonSerializer.Deserialize<JsonElement>(
            "{\"type\":\"object\",\"properties\":{\"count\":{\"type\":\"integer\"}},"
                + "\"required\":[\"count\"],\"additionalProperties\":false}"
        );
        var graph = new WorkflowDesign(
            "test",
            "Test",
            "start",
            [],
            Data: new(
            2,
            [new(
            "value",
            "run",
            schema
        )]
        )
        );
        var typed = new TypedWorkflow(graph, new Catalog());
        var failure = new OperationalFailure("upstream", "Original failure");
        var binding = new ValueBinding("reference", Source: "vars.value.count");
        Assert.Same(
            failure,
            typed.ResolveOperational(
            binding,
            new Dictionary<string, OperationalValue<JsonElement>>
            {
                [
            "vars.value"
        ] = failure
            }
        ).Value
        );
        OperationalValue<JsonElement> value = typed.ResolveOperational(
            binding,
            new Dictionary<string, OperationalValue<JsonElement>>
            {
                [
                "vars.value"
            ] = new Successful<JsonElement>(
                JsonSerializer.Deserialize<JsonElement>(
                "{\"count\":42}"
            )
            )
            }
        );
        Assert.Equal(42, Assert.IsType<Successful<JsonElement>>(value.Value).Value.GetInt32());
        Assert.Throws<InvalidDataException>(
            () => typed.ResolveOperational(
            binding,
            new Dictionary<string, OperationalValue<JsonElement>>()
        )
        );
    }

    /// <summary>
    /// Preserves nested unsuccessful evidence and skips unused fallback bindings.
    /// </summary>
    [Fact]
    public void NestedBindingsRetainAllUnsuccessfulEvidenceAndDoNotInspectUnusedFallbacks()
    {
        JsonElement schema = JsonSerializer.Deserialize<JsonElement>("{\"type\":\"integer\"}");
        var graph = new WorkflowDesign(
            "test",
            "Test",
            "start",
            [],
            Data: new(
            2,
            [new("first", "run", schema), new("second", "run", schema)]
        )
        );
        var typed = new TypedWorkflow(graph, new Catalog());
        var first = new OperationalFailure("first", "First failure", new("run", "first-visit"));
        var second = new OperationalCancelled("cancel", new("run", "second-visit"));
        var binding = new ValueBinding(
            "object",
            Properties: new()
            {
                ["array"] = new("array", Items: [new("reference", Source: "vars.second")]),
                [
                "object"
            ] = new(
                "object",
                Properties: new()
                {
                    [
                "value"
            ] = new(
                "reference",
                Source: "vars.first"
            )
                }
            )
            }
        );
        var observed = new Dictionary<string, OperationalValue<JsonElement>>();
        OperationalValue<JsonElement> result = typed.ResolveOperational(
            binding,
            new Dictionary<string, OperationalValue<JsonElement>>
            {
                ["vars.first"] = first,
                ["vars.second"] = second
            },
            (source, value) => observed.Add(source, value)
        );
        Assert.Same(first, result.Value);
        Assert.Same(first, observed["vars.first"].Value);
        Assert.Same(second, observed["vars.second"].Value);
        Assert.Equal(2, observed.Count);
    }

}
