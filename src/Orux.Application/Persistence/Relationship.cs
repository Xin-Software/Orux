namespace Orux.Application.Persistence;

/// <summary>Reads relationship projections.</summary>
public interface IRelationshipReader
{
    /// <summary>Returns exchange edges for exchange links.</summary>
    List<ExchangeEdgesProjection> ExchangeEdges(string events);
    /// <summary>Returns pair links for exchange links.</summary>
    List<PairLinksProjection> PairLinks(long seq, long olderSeq);
    /// <summary>Reads exchange links data for change link.</summary>
    long? ReadChangeLink(long a, long b);
    /// <summary>Counts item.</summary>
    object? CountItem(string item);
    /// <summary>Reads graph cursor data for index dialogue links.</summary>
    object? ReadIndexDialogueLinks();
    /// <summary>Reads relationship reviews data for latest review.</summary>
    object? ReadLatestReview(long newer, long older);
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
    /// <summary>Inserts exchange links data for associate.</summary>
    int InsertAssociate(string newer, string older, string kind, bool active);
    /// <summary>Inserts exchange links data for suggest correction.</summary>
    int InsertSuggestCorrection(long newer, long older);
    /// <summary>Updates graph cursor data for index dialogue links.</summary>
    int UpdateIndexDialogueLinks(long after);
    /// <summary>Updates relationship reviews data for save assessment.</summary>
    int UpdateSaveAssessment(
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
