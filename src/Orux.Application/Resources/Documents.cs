using System.Text.Json;

namespace Orux.Application.Resources;

/// <summary>Carries document index data.</summary>
public sealed record DocumentIndex(string[] Exact, string[] Semantic);

/// <summary>Carries document definition data.</summary>
public sealed record DocumentDefinition(
    string Name,
    int Version,
    JsonElement Schema,
    DocumentIndex? Index = null)
{
    /// <summary>Compiles a value schema.</summary>
    public ValueSchema Compile()
    {
        ValueSchema schema = ValueSchema.Compile(Schema);
        if (schema.Type != "object" || schema.Nullable || schema.ContainsContext)
            throw new ApiError(422, "invalid_document_schema");
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 64 || Version < 1)
            throw new ApiError(422, "invalid_definition");
        if (Index != null)
        {
            ValidateFields(schema, Index.Exact, false);
            ValidateFields(schema, Index.Semantic, true);
        }
        return schema;
    }

    private static void ValidateFields(ValueSchema schema, string[] fields, bool arrays)
    {
        if (fields is not { Length: <= 8 } || fields.Distinct().Count() != fields.Length)
            throw new ApiError(422, "invalid_index");
        foreach (string field in fields)
        {
            if (string.IsNullOrWhiteSpace(field))
                throw new ApiError(422, "invalid_index");
            ValueSchema? property = schema.Property(field, false);
            if (arrays && property?.Type == "array")
                property = property.Property("0", false);
            if (property?.Type != "string")
                throw new ApiError(422, "invalid_index");
        }
    }
}
