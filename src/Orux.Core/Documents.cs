using System.Text.Json;

namespace Orux.Core;

internal sealed record DocumentIndex(string[] Exact, string[] Semantic);

internal sealed record DocumentDefinition(
    string Name,
    int Version,
    JsonElement Schema,
    DocumentIndex? Index = null
)
{
    internal ValueSchema Compile()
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

internal sealed record DocumentLink(string Kind, string Id);

internal sealed record DocumentEdit(
    string Name,
    int Version,
    string RunId,
    long ExpectedRevision,
    JsonElement Payload,
    string? Id = null,
    DocumentLink[]? Links = null,
    bool Personal = false
);

internal sealed record SourceReference(
    string Reference,
    string Id,
    long Revision,
    int Version,
    string RetrievedAt,
    string Kind
);

internal sealed record StoredDocument(
    string Id,
    string RunId,
    long Revision,
    string Name,
    int Version,
    JsonElement Payload,
    DocumentLink[] Links,
    string Created,
    bool Personal,
    string[]? EvidenceEvents = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    )]
    SourceReference[]? References = null
);
