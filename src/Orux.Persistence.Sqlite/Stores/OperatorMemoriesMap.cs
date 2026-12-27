using Orux.Core;

namespace Orux.Persistence.Sqlite;

[LedgerTable("OperatorMemories")]
internal sealed partial class SqliteMemoryStore
{
    private long GetIdByRun(string run) =>
        db.Scalar<long>("SELECT id FROM operator_memories WHERE run=@run", new { run });

    public MemoryNote? Load(string owner, string run)
    {
        return db.Query<NoteState>(
            """
            SELECT coalesce(m.revision,0) AS Revision, s.rowid IS NOT NULL AS Visible
            FROM runs r LEFT JOIN operator_memories m ON m.run=r.id
            LEFT JOIN memory_search s ON s.rowid=m.id
            WHERE r.id=@run AND r.owner=@owner
            """,
            new { run, owner }).Select(r => new MemoryNote(run, r.Revision, r.Visible))
            .SingleOrDefault();
    }

    private sealed class NoteState
    {
        public long Revision { get; init; }
        public bool Visible { get; init; }
    }

    public bool Save(MemoryNote note)
    {
        if (note.Revision == 1 && note.Visible)
            StartNote(note.Run);
        if (AdvanceRevision(note.Run, note.Revision - 1) != 1)
            return false;
        long id = GetIdByRun(note.Run);
        if (note.Visible)
        {
            string text = note.Text ?? throw new InvalidOperationException("Missing note.");
            RecordRevision(id, note.Revision, text);
            IndexNote(id, text);
        }
        else
        {
            RemoveNoteIndex(id);
            RemoveRevisions(id);
        }
        return true;
    }

    private List<SearchMemoriesProjection> SearchMemories(
        string owner,
        string? run,
        long offset,
        bool recent,
        string phrase,
        int limit)
    {
        string ordering = recent
            ? "ORDER BY v.created DESC,m.id DESC"
            : "AND memory_search MATCH @phrase ORDER BY rank,m.id DESC";
        return db.Query<SearchMemoriesProjection>(
            $"""
            SELECT m.run,r.session,m.revision, json_extract(v.document,'$.text') AS Content,
                v.created
            FROM operator_memories m JOIN runs r ON r.id=m.run
            JOIN memory_revisions v ON v.memory=m.id AND v.revision=m.revision
            JOIN memory_search ON memory_search.rowid=m.id
            WHERE r.owner=@owner AND (@run IS NULL OR m.run=@run) {ordering} LIMIT @limit
                OFFSET @offset
            """,
            new { owner, run, offset, phrase, limit });
    }

    private int StartNote(string run) =>
        db.Execute(
            """
            INSERT OR IGNORE INTO operator_memories(run,revision) VALUES(@run,0)
            """,
            new { run });

    private int AdvanceRevision(string run, long expectedRevision) =>
        db.Execute(
            """
            UPDATE operator_memories SET revision=revision+1 WHERE run=@run AND
                revision=@expectedRevision
            """,
            new { run, expectedRevision });

    public MemoryPage Search(
        string owner,
        string query,
        string? run,
        long offset,
        int pageSize = 25)
    {
        if (query.Contains('\0'))
            throw new ApiError(422, "invalid_query");
        bool recent = string.IsNullOrWhiteSpace(query);
        string phrase = "\"" + query.Replace("\"", "\"\"") + "\"";
        List<OperatorMemory> matches;
        lock (db.Sync)
            matches = SearchMemories(
                          owner,
                          run,
                          offset,
                          recent,
                          phrase,
                          pageSize + 1)
                .Select(row => new OperatorMemory(
                    row.Run,
                    row.Session,
                    row.Revision,
                    row.Content,
                    row.Created))
                .ToList();
        if (matches.Count <= pageSize)
            return new(matches, null);
        matches.RemoveAt(pageSize);
        return new(matches, offset + pageSize);
    }

    /// <summary>Projects search memories data from operator memories.</summary>
    private sealed class SearchMemoriesProjection
    {
        /// <summary>Gets the session.</summary>
        public string? Session { get; init; }
        /// <summary>Gets the run.</summary>
        public string Run { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Gets the content.</summary>
        public string Content { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
    }
}
