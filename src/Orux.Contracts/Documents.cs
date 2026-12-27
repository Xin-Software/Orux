using System.Text.Json;

namespace Orux.Contracts;

/// <summary>Carries document link data.</summary>
public sealed record DocumentLink(string Kind, string Id);

/// <summary>Carries document edit data.</summary>
public sealed record DocumentEdit(
    string Name,
    int Version,
    string RunId,
    long ExpectedRevision,
    JsonElement Payload,
    string? Id = null,
    DocumentLink[]? Links = null,
    bool Personal = false);

/// <summary>Carries source reference data.</summary>
public sealed record SourceReference(
    string Reference,
    string Id,
    long Revision,
    int Version,
    string RetrievedAt,
    string Kind);

/// <summary>Carries stored document data.</summary>
public sealed record StoredDocument(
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
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SourceReference[]? References = null);
