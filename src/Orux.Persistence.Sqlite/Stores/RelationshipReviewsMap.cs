namespace Orux.Persistence.Sqlite;

[LedgerTable("RelationshipReviews")]
internal sealed partial class SqliteRelationshipStore
{
    public object? ReadLatestReview(long newer, long older) =>
        db.Scalar(
            """
            SELECT coalesce(max(revision),0) FROM relationship_reviews
            WHERE newer=@newer AND older=@older
            """,
            new { newer, older });

    public List<ReviewsProjection> ReadReviews(
        long seq,
        long olderSeq,
        long before,
        int limit) =>
        db.Query<ReviewsProjection>(
            """
            SELECT revision,previous,kind,confidence,basis,evidence FROM relationship_reviews
            JOIN relationship_changes USING(item,newer,older)
            WHERE newer=@seq AND older=@olderSeq AND revision<@before ORDER BY revision DESC LIMIT
                @limit
            """,
            new { seq, olderSeq, before, limit });

    public List<ReplayLinkProjection> ReplayLink(
        string item,
        long newer,
        long older) =>
        db.Query<ReplayLinkProjection>(
            """
            SELECT previous,kind,revision,confidence,basis,evidence FROM relationship_reviews
            JOIN relationship_changes USING(item,newer,older)
            WHERE item=@item AND newer=@newer AND older=@older
            """,
            new { item, newer, older });

    public int UpdateSaveAssessment(
        string item,
        long a,
        long b,
        int confidence,
        string basis,
        string evidence) =>
        db.Execute(
            """
            UPDATE relationship_reviews SET confidence=@confidence,basis=@basis,
                evidence=@evidence
            WHERE item=@item AND newer=@a AND older=@b
            """,
            new { item, a, b, confidence, basis, evidence });
}
