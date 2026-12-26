namespace Orux.Persistence.Sqlite;

internal sealed class SqliteExchangeLinksMap(SqliteWriteContext db) : ExchangeLinksMap
{

    internal override List<ExchangeEdgesRow> ExchangeEdges(string events) =>
        db.Query<ExchangeEdgesRow>(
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

    internal override List<PairLinksRow> PairLinks(long seq, long olderSeq) =>
        db.Query<PairLinksRow>(
            """
            SELECT kind,origin FROM exchange_links WHERE newer=@seq AND older=@olderSeq AND active
            """,
            new { seq, olderSeq });

    internal override long? ReadChangeLink(long a, long b) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM exchange_links WHERE newer=@a AND older=@b AND origin='operator'
            """,
            new { a, b });

    internal override int InsertAssociate(string newer, string older, string kind, bool active) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO exchange_links(newer, older, kind, origin, active) SELECT
                n.seq,o.seq,@kind,'operator',@active FROM dialogue_turns n,dialogue_turns o
            WHERE n.event=@newer AND o.event=@older AND n.thread=o.thread
                AND n.route IS o.route AND n.seq>o.seq
            """,
            new { newer, older, kind, active });

    internal override int InsertChangeLink(long newer, long older, string kind) =>
        db.Execute(
            """
            INSERT OR REPLACE INTO exchange_links(newer, older, kind, origin, active)
                VALUES(@newer,@older,@kind,'discovery',1)
            """,
            new { newer, older, kind });

    internal override int InsertSuggestCorrection(long newer, long older) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO exchange_links(newer, older, kind, origin, active)
                VALUES(@newer,@older,'supersedes','inferred',1)
            """,
            new { newer, older });

    internal override int UpdateChangeLink(long a, long b) =>
        db.Execute(
            "UPDATE exchange_links SET active=0 WHERE newer=@a AND older=@b",
            new { a, b });
}
