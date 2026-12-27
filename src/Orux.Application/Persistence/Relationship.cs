namespace Orux.Application.Persistence;

/// <summary>Reads relationship projections.</summary>
public interface IRelationshipReader
{
    /// <summary>Returns exchange edges for exchange links.</summary>
    List<ExchangeEdgesProjection> ExchangeEdges(string events);
    /// <summary>Returns pair links for exchange links.</summary>
    List<PairLinksProjection> PairLinks(long seq, long olderSeq);
    /// <summary>Reads exchange links data for change link.</summary>
    bool IsOperatorLink(long a, long b);
    /// <summary>Counts item.</summary>
    long CountItem(string item);
    /// <summary>Dialogue cursor.</summary>
    long DialogueCursor();
    /// <summary>Reads relationship reviews data for latest review.</summary>
    long ReadLatestReview(long newer, long older);
    /// <summary>Reads relationship reviews data for reviews.</summary>
    List<ReviewsProjection> ReadReviews(
        long seq,
        long olderSeq,
        long before,
        int limit);
    /// <summary>Returns replay link for relationship reviews.</summary>
    List<ReplayLinkProjection> ReplayLink(
        string item,
        long newer,
        long older);
    /// <summary>Returns document neighbours for document edges.</summary>
    List<string> DocumentNeighbours(string seedId, long revision);
    /// <summary>Returns scope links for document edges.</summary>
    List<ScopeLinksProjection> ScopeLinks(string docId, long revision);
}

/// <summary>Persists relationship changes in the command transaction.</summary>
public interface IRelationshipStore : IRelationshipReader
{
    /// <summary>Associate.</summary>
    int Associate(string newer, string older, string kind, bool active);
    /// <summary>Suggest correction.</summary>
    void SuggestCorrection(long newer, long older);
    /// <summary>Advance dialogue cursor.</summary>
    void AdvanceDialogueCursor(long after);
    /// <summary>Save assessment.</summary>
    void SaveAssessment(
        string item,
        long a,
        long b,
        int confidence,
        string basis,
        string evidence);

    /// <summary>Loads the current relationship and its review revision.</summary>
    ExchangeLink Load(long newer, long older);

    /// <summary>Replaces a link and records the change for replay.</summary>
    void Save(ExchangeLink current, string kind, string item, string? run);
}
