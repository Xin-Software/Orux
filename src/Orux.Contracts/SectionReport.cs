namespace Orux.Contracts;

/// <summary>Reports estimated context selection without storing message contents.</summary>
/// <param name="Preferred">Resolved preferred input tokens before hard limits.</param>
/// <param name="Ceiling">Maximum estimated input after the output reservation, if known.</param>
/// <param name="FixedTokens">Identity, instructions and declarations.</param>
/// <param name="Before">Variable token estimates before selection.</param>
/// <param name="After">Variable token estimates after selection.</param>
/// <param name="OmittedBatches">Complete tool batches removed from provider input.</param>
/// <param name="Sources">Offsets into the unprojected activation checkpoint.</param>
public sealed record SectionReport(
    int? Preferred,
    int? Ceiling,
    int FixedTokens,
    Dictionary<string, int> Before,
    Dictionary<string, int> After,
    int OmittedBatches,
    SectionSources Sources)
{
    /// <summary>Gets the pinned context manager revision for the projection.</summary>
    public string? ManagerRevision { get; init; }
}

/// <summary>Locates selected sources without copying any prompt content or identifiers.</summary>
/// <param name="FirstTurn">Index of the first retained recent exchange.</param>
/// <param name="TurnCount">Number of consecutive recent exchanges supplied.</param>
/// <param name="SkippedRecall">Number of omitted leading memory-only tool batches.</param>
/// <param name="ReleasedFields">Optional orientation fields removed from the request.</param>
public sealed record SectionSources(
    int FirstTurn,
    int TurnCount,
    int SkippedRecall,
    string[] ReleasedFields);
