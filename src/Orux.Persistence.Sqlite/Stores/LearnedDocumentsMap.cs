namespace Orux.Persistence.Sqlite;

internal sealed class LearnedDocumentsMap(SqliteWriteContext db)
{
    internal sealed class CitedHistoryRow
    {
        internal string Event { get; init; } = null!;
    }

    internal sealed class ReplayLearningRow
    {
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
    }

    internal List<CitedHistoryRow> CitedHistory(
        string cueId,
        long revision,
        string? origin,
        string profile) =>
        db.Query<CitedHistoryRow>(
            """
            SELECT DISTINCT b.event,b.seq FROM learned_documents l
            JOIN json_each(l.evidence) j JOIN brain_inbox b ON b.event=j.value
            JOIN runs r ON r.id=b.run LEFT JOIN sessions s ON s.id=r.session AND s.environment
                IS NOT NULL
            WHERE l.id=@cueId AND l.revision=@revision AND b.seq<(SELECT seq FROM brain_inbox
                WHERE event=@origin)
              AND b.state='handled' AND instr(b.event,' ')=0
              AND coalesce(substr(s.environment,2),'none')=@profile
            ORDER BY b.seq DESC LIMIT 24
            """,
            new { cueId, revision, origin, profile });

    internal List<ReplayLearningRow> ReplayLearning(
        string activation,
        string operation) =>
        db.Query<ReplayLearningRow>(
            """
            SELECT id,revision FROM learned_documents
            WHERE activation=@activation AND batch=@operation ORDER BY rowid
            """,
            new { activation, operation });

    internal int InsertLearnDocument(
        string documentId,
        long revision,
        string activation,
        string evidence,
        string batch) =>
        db.Execute(
            """
            INSERT INTO learned_documents(id, revision, activation, evidence, batch)
                VALUES(@documentId,@revision,@activation,@evidence,@batch)
            """,
            new { documentId, revision, activation, evidence, batch });
}
