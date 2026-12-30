namespace Orux.Contracts;

/// <summary>Carries document matches data.</summary>
public sealed record DocumentMatches(
    IReadOnlyList<StoredDocument> Items,
    bool SemanticComplete);

/// <summary>Carries find documents data.</summary>
public sealed record FindDocuments(
    string Text,
    bool Personal,
    string? Name,
    string? Model,
    float[]? Vector,
    bool Follow);
