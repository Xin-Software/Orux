namespace Orux.Persistence.Sqlite;

internal sealed class MemoryTermsMap(SqliteWriteContext db)
{
    internal sealed class AssociatedRow
    {
        internal string? Expectation { get; init; }
        internal string? ReconsiderWhen { get; init; }
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal string Title { get; init; } = null!;
        internal string Content { get; init; } = null!;
    }

    internal List<AssociatedRow> Associated(
        string terms,
        string phrase,
        string profile,
        string procedureMemory,
        string run) =>
        db.Query<AssociatedRow>(
            """
            WITH hits AS (
                SELECT id,count(*) AS matches,max(length(phrase)) AS specificity
                FROM memory_terms WHERE word IN (SELECT value FROM json_each(@terms))
                    AND instr(@phrase,' '||phrase||' ')>0 GROUP BY id
            )
            SELECT d.id,d.revision, json_extract(v.payload,'$.scope') AS Title,
                json_extract(v.payload,'$.cue') AS Content, CASE WHEN d.name=@procedureMemory
                THEN json_extract(v.payload,'$.expectation') END AS Expectation, CASE WHEN
                d.name=@procedureMemory THEN json_extract(v.payload,'$.reconsiderWhen') END AS
                ReconsiderWhen FROM hits h JOIN documents d USING(id) JOIN document_versions v
                USING(id,revision)
            JOIN learned_documents l USING(id,revision)
            WHERE d.owner='local' AND d.personal=1
                AND coalesce(json_extract(v.payload,'$.profile'),@profile)=@profile
                AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=d.id)
                AND NOT EXISTS(SELECT 1 FROM memory_presentations p
                    WHERE p.run=@run AND p.id=d.id AND p.revision=d.revision)
            ORDER BY matches DESC,specificity DESC,json_extract(v.payload,'$.profile') IS NULL,
                v.created DESC,length(json_extract(v.payload,'$.cue')),d.rowid DESC LIMIT 32
            """,
            new { terms, phrase, profile, procedureMemory, run });

    internal long? ReadReminders() =>
        db.Scalar<long?>("SELECT 1 FROM memory_terms LIMIT 1");

    internal int InsertIndexAssociations(string word, string phrase, string documentId) =>
        db.Execute(
            """
            INSERT INTO memory_terms(word, phrase, id) VALUES(@word,@phrase,@documentId)
            """,
            new { word, phrase, documentId });
}
