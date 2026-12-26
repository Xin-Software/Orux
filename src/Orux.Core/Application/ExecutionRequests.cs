namespace Orux.Core;

internal sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete);

internal sealed record FindDocuments(
    string Text,
    bool Personal,
    string? Name,
    string? Model,
    float[]? Vector,
    bool Follow);
