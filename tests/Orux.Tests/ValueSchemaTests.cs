using System.Text.Json;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies the supported schema contracts and validation rules.</summary>
public sealed class ValueSchemaTests
{
    private static JsonElement Json(string json) => JsonSerializer.Deserialize<JsonElement>(json);
    private static ValueSchema Compile(string schema) => ValueSchema.Compile(Json(schema));

    /// <summary>Verifies that schema validation preserves JSON wire types.</summary>
    [Theory]
    [InlineData("integer", "1", true)]
    [InlineData("number", "1", true)]
    [InlineData("integer", "1.5", false)]
    [InlineData("integer", "\"1\"", false)]
    [InlineData("boolean", "\"true\"", false)]
    [InlineData("string", "true", false)]
    [InlineData("integer", "9007199254740991", true)]
    [InlineData("number", "9007199254740992", false)]
    [InlineData("number", "0.1234567890123456789", false)]
    [InlineData("number", "1e-100", false)]
    [InlineData("number", "1.5", true)]
    public void PreservesWireTypes(string type, string value, bool valid)
    {
        ValueSchema schema = Compile($$"""{"type":"{{type}}"}""");
        if (valid)
            schema.Validate(Json(value));
        else
            Assert.Throws<InvalidDataException>(() => schema.Validate(Json(value)));
    }

    /// <summary>
    /// Verifies that schema assignability depends on the source and target roles.
    /// </summary>
    [Theory]
    [InlineData("""{"type":"integer"}""", """{"type":"number"}""", true)]
    [InlineData("""{"type":"number"}""", """{"type":"integer"}""", false)]
    [InlineData("""{"type":"integer","minimum":1}""", """{"type":"number","minimum":0}""", true)]
    [InlineData("""{"type":"integer"}""", """{"type":"number","minimum":0}""", false)]
    [InlineData(
        """{"type":"string","enum":["a"]}""",
        """{"type":"string","enum":["a","b"]}""",
        true
    )]
    [InlineData("""{"type":["string","null"]}""", """{"type":"string"}""", false)]
    [InlineData(
        """{"type":"array","items":{"type":"integer"}}""",
        """{"type":"array","items":{"type":"number"}}""",
        true
    )]
    [InlineData(
        """{"type":"object","properties":{"x":{"type":"integer"}}}""",
        """{"type":"object","properties":{"x":{"type":"number"}},"required":["x"]}""",
        false
    )]
    [InlineData(
        """{"type":"object"}""",
        """{"type":"object","additionalProperties":false}""",
        false
    )]
    [InlineData(
        """{"type":"object"}""",
        """{"type":"object","properties":{"x":{"type":"number"}}}""",
        false
    )]
    public void CompatibilityIsDirectional(string source, string target, bool expected) =>
        Assert.Equal(expected, Compile(source).AssignableTo(Compile(target)));

    /// <summary>Verifies that assignable targets accept each tested source value.</summary>
    [Fact]
    public void AssignmentGuaranteesAcceptanceForRepresentativeValues()
    {
        string[] types = ["null", "boolean", "integer", "number", "string", "object"];
        List<ValueSchema> schemas = types.Select(t => Compile($$"""{"type":"{{t}}"}""")).ToList();
        schemas.AddRange(
            types.Where(
            t => t != "null"
        ).Select(
            t => Compile(
            $$"""{"type":["{{t}}","null"]}"""
        )
        )
        );
        schemas.AddRange(
            new[] {
            """{"type":["integer","null"],"enum":[null,1]}""",
            """{"type":"number","minimum":-1,"maximum":1}""",
            """{"type":"object","properties":{"x":{"type":"number"}}}""",
            """
            {"type":"object","properties":{"x":{"type":"integer"}},"required":["x"],
             "additionalProperties":false}
            """,
            """{"type":"array","items":{"type":["number","null"]}}""",
            """{"type":"array","items":{"type":"integer"},"maxItems":1}"""
        }.Select(Compile)
        );
        string[] examples =
        [
            "null", "false", "true", "0", "1", "1.5", "-1", "20", "\"1\"", "{}", "[]", "[1]",
            "[null,1]", """{"x":1}""", """{"x":false}""", """{"extra":[]}"""
        ];
        JsonElement[] values = examples.Select(Json).ToArray();
        foreach (ValueSchema? source in schemas)
            foreach (JsonElement value in values)
            {
                try { source.Validate(value); } catch (InvalidDataException) { continue; }
                foreach (ValueSchema? target in schemas.Where(
                    source.AssignableTo
                )) target.Validate(
                    value
                );
            }
    }

    /// <summary>Verifies that the model argument envelope preserves the logical value.</summary>
    [Theory]
    [InlineData("string", "\"[42]\"")]
    [InlineData("integer", "42")]
    [InlineData("boolean", "false")]
    [InlineData("null", "null")]
    public void ModelArgumentEnvelopePreservesLogicalValue(string type, string data)
    {
        var contract = new CallValue("schema", Contract: Json($$"""{"type":"{{type}}"}"""));
        JsonElement arguments = JsonSerializer.SerializeToElement(new { input = Json(data) });
        string wire = contract.ToolInput(arguments);
        contract.Validate(wire);
        Assert.True(JsonElement.DeepEquals(Json(data), (JsonElement)contract.Decode(wire)));
    }

    /// <summary>
    /// Verifies that resolved references remain pinned and preserve optional nulls.
    /// </summary>
    [Fact]
    public void ReferencesFreezeTheResolvedRevisionAndPreserveOptionalNull()
    {
        var definitions = new Dictionary<string, JsonElement>
        {
            [
            "global:Outcome"
        ] = Json(
            """{"type":["boolean","null"]}"""
        )
        };
        JsonElement request = Json(
            """
            {"type":"object","properties":{"x":{"$ref":"global:Outcome"}},
             "additionalProperties":false}
            """
        );
        ValueSchema pinned = ValueSchema.Compile(request, definitions);
        definitions["global:Outcome"] = Json("""{"type":"string"}""");
        pinned.Validate(Json("""{"x":null}"""));
        pinned.Validate(Json("{}"));
        Assert.Null(pinned.Property("x"));
        Assert.Throws<InvalidDataException>(() => pinned.Validate(Json("""{"x":"true"}""")));
        Assert.Throws<InvalidDataException>(
            () => pinned.Validate(
            Json(
            """{"x":true,"x":false}"""
        )
        )
        );
        Assert.Throws<InvalidDataException>(
            () => ValueSchema.Compile(
            request,
            definitions
        ).Validate(
            Json(
            """{"x":true}"""
        )
        )
        );
    }

    /// <summary>Verifies that the compiler rejects unsupported schemas.</summary>
    [Theory]
    [InlineData("""{"type":"string","pattern":"x*"}""")]
    [InlineData("""{"$ref":"https://schemas.invalid/test"}""")]
    [InlineData("""{"$ref":"local:unknown"}""")]
    [InlineData("""{"type":"string","type":"integer"}""")]
    [InlineData("""{"type":"array"}""")]
    [InlineData("""{"type":"integer","enum":["1"]}""")]
    public void UnsupportedSchemasFailClosed(string schema) =>
        Assert.Throws<InvalidDataException>(() => Compile(schema));

    /// <summary>Verifies that recursion and repeated reference expansion are bounded.</summary>
    [Fact]
    public void RecursionAndRepeatedExpansionAreBounded()
    {
        JsonElement reference = Json("""{"$ref":"local:Nested"}""");
        Assert.Throws<InvalidDataException>(
            () => ValueSchema.Compile(
            reference,
            new Dictionary<string, JsonElement>
            {
                [
            "local:Nested"
        ] = reference
            }
        )
        );
        var defs = new Dictionary<string, JsonElement>
        {
            [
            "local:0"
        ] = Json(
            """{"type":"integer"}"""
        )
        };
        for (int i = 1; i <= 8; i++)
            defs[
                "local:" + i
            ] = Json(
                """
                {"type":"object","properties":{"a":{"$ref":"local:N"},"b":{"$ref":"local:N"}}}
                """.Replace(":N", ":" + (i - 1))
            );
        Assert.Throws<InvalidDataException>(() => ValueSchema.Compile(defs["local:8"], defs));
    }
}
