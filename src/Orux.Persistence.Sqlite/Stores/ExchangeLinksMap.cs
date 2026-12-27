namespace Orux.Persistence.Sqlite;

[LedgerTable("ExchangeLinks")]
internal sealed partial class SqliteRelationshipStore
{
    public List<ExchangeEdgesProjection> ExchangeEdges(string events) =>
        db.Query<ExchangeEdgesProjection>(
            """
            WITH selected AS (SELECT value FROM json_each(@events))
            SELECT 'event:'||n.event AS Source,kind, 'event:'||o.event AS Target,origin
            FROM exchange_links l
            JOIN dialogue_turns n ON n.seq=l.newer
            JOIN dialogue_turns o ON o.seq=l.older
            WHERE active AND newer IN selected AND older IN selected
            ORDER BY newer,older,kind
            """,
            new { events });

    public List<PairLinksProjection> PairLinks(long seq, long olderSeq) =>
        db.Query<PairLinksProjection>(
            """
            SELECT kind,origin FROM exchange_links WHERE newer=@seq AND older=@olderSeq AND active
            """,
            new { seq, olderSeq });

    public long? ReadChangeLink(long a, long b) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM exchange_links WHERE newer=@a AND older=@b AND origin='operator'
            """,
            new { a, b });

    public int InsertAssociate(string newer, string older, string kind, bool active) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO exchange_links(newer, older, kind, origin, active) SELECT
                n.seq,o.seq,@kind,'operator',@active FROM dialogue_turns n,dialogue_turns o
            WHERE n.event=@newer AND o.event=@older AND n.thread=o.thread
                AND n.route IS o.route AND n.seq>o.seq
            """,
            new { newer, older, kind, active });

    private int InsertLink(long newer, long older, string kind) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO exchange_links(newer, older, kind, origin, active)
                VALUES(@newer,@older,@kind,'discovery',1)
            """,
            new { newer, older, kind });

    public int InsertSuggestCorrection(long newer, long older) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO exchange_links(newer, older, kind, origin, active)
                VALUES(@newer,@older,'supersedes','inferred',1)
            """,
            new { newer, older });

    private int UpdateChangeLink(long a, long b) =>
        db.Execute(
            "UPDATE exchange_links SET active=0 WHERE newer=@a AND older=@b",
            new { a, b });

    public ExchangeLink Load(long newer, long older) =>
        new(
            newer,
            older,
            PairLinks(newer, older).SingleOrDefault()?.Kind ?? "none",
            (long)ReadLatestReview(newer, older)!);

    public void Save(ExchangeLink current, string kind, string item, string? run)
    {
        UpdateChangeLink(current.Newer, current.Older);
        if (kind != "none")
            InsertLink(current.Newer, current.Older, kind);
        RecordLinkChange(
            item,
            current.Newer,
            current.Older,
            current.Kind,
            kind,
            run);
    }
}
