namespace Orux.Core;

/// <summary>Configures a preferred input size and relative shares for brain requests.</summary>
/// <param name="PreferredTokens">Preferred input tokens including declarations.</param>
/// <param name="PreferredPercent">Preferred percentage of the model window.</param>
/// <param name="Shares">Allocation of input after fixed declarations and identity.</param>
public sealed record ContextSections(
    int? PreferredTokens = null,
    int? PreferredPercent = null,
    SectionShares? Shares = null)
{
    /// <summary>Checks that every section limit is within bounds.</summary>
    public bool Valid()
    {
        if (PreferredTokens is <= 0 || PreferredPercent is < 1 or > 100)
            return false;
        return (PreferredTokens == null || PreferredPercent == null)
            && (Shares == null || Shares.Valid());
    }

    /// <summary>Resolves the supplied references.</summary>
    public ContextSections Resolve(ContextSections? profile, int? window)
    {
        ContextSections size = PreferredTokens == null && PreferredPercent == null
            ? profile ?? this : this;
        int? percent = size.PreferredPercent;
        if (percent == null && window >= 1000000)
            percent = 25;
        int? tokens = size.PreferredTokens;
        if (tokens == null && percent != null && window != null)
            tokens = Math.Max(1, (int)((long)window.Value * percent.Value / 100));
        return new(tokens, null, Shares ?? profile?.Shares ?? new());
    }
}

/// <summary>Divides the preferred variable input between four logical sections.</summary>
/// <param name="Conversation">Recent dialogue share.</param>
/// <param name="Memory">Retrieved evidence share.</param>
/// <param name="Work">Current stimulus and operational state share.</param>
/// <param name="Execution">Tool exchange share.</param>
public sealed record SectionShares(
    int Conversation = 20,
    int Memory = 15,
    int Work = 20,
    int Execution = 45)
{
    internal bool Valid() =>
        new[] { Conversation, Memory, Work, Execution }.All(n => n is >= 0 and <= 100)
        && Conversation + Memory + Work + Execution == 100;
}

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
