using Microsoft.Data.Sqlite;
using Orux.Application.Exploration;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

[LedgerTable("ConversationSlots")]
[LedgerTable("ConversationSummaries")]
[LedgerTable("GraphNodes")]
[LedgerTable("GraphVersions")]
[LedgerTable("GraphSearch")]
[LedgerTable("GraphReads")]
[LedgerTable("GraphWrites")]
[LedgerTable("GraphEdges")]
[LedgerTable("GraphKnown")]
[LedgerTable("GraphAccess")]
[LedgerTable("GraphBodies")]
internal sealed class GraphStore(SqliteWriteContext db) : IGraphStore
{
    public string OpenExperience(string eventId)
    {
        db.Execute(
            """
            INSERT OR IGNORE INTO conversation_slots(event,seq)
            SELECT @eventId,number FROM next_memory_number
            """,
            new { eventId });
        return GraphMemory.Address(db.Scalar<long>(
            "SELECT seq FROM conversation_slots WHERE event=@eventId",
            new { eventId }));
    }

    public int CallCount(string run) => db.Scalar<int>(
        "SELECT count(*) FROM conversation_calls WHERE run=@run",
        new { run });

    public string? Call(string run, string id, int offset) => db.Scalar<string>(
        """
        SELECT body FROM conversation_calls WHERE run IN (
            SELECT b.run FROM brain_inbox b JOIN conversation_slots s USING(event)
            WHERE b.run=@run AND b.state='running' AND 'm'||s.seq=@id
            UNION ALL
            SELECT b.run FROM dialogue_turns d JOIN brain_inbox b USING(event)
            JOIN graph_visible v ON v.id='m'||d.seq JOIN graph_known k ON k.id=v.id
            WHERE v.id=@id AND k.run=@run)
        ORDER BY rowid LIMIT 1 OFFSET @offset
        """,
        new { run, id, offset });

    public GraphMemory? LatestSummary(string thread)
    {
        string? data = db.Scalar<string>(
            """
            SELECT v.data FROM conversation_summaries s JOIN graph_visible v USING(id)
            WHERE s.thread=@thread ORDER BY s.rowid DESC LIMIT 1
            """,
            new { thread });
        return data == null ? null : Parse(data);
    }

    public void AddSummary(string thread, string id) => db.Execute(
        "INSERT INTO conversation_summaries(thread,id) VALUES(@thread,@id)",
        new { thread, id });

    private static GraphMemory Parse(string json) =>
        JsonSerializer.Deserialize<GraphMemory>(json)!;

    public GraphMemory? Find(string id, long ceiling)
    {
        string? data = db.Scalar<string>(
            """
            WITH RECURSIVE targets(id) AS (
                SELECT @id UNION SELECT n.redirect FROM targets t JOIN graph_nodes n USING(id)
                WHERE n.redirect IS NOT NULL)
            SELECT data FROM graph_visible JOIN targets USING(id)
            WHERE NOT EXISTS(SELECT 1 FROM json_each(data,'$.Sources') WHERE value>@ceiling)
            """,
            new { id, ceiling });
        return data == null ? null : Parse(data);
    }

    public List<GraphMemory> Search(string terms, long ceiling, int limit, int offset = 0)
    {
        if (terms.Length == 0 || limit <= 0)
            return [];
        try
        {
            return db.Query<string>(
                """
                SELECT g.data FROM graph_search f JOIN graph_visible g ON g.num=f.rowid
                WHERE graph_search MATCH @terms
                AND NOT EXISTS(SELECT 1 FROM json_each(g.data,'$.Sources') WHERE value>@ceiling)
                ORDER BY bm25(graph_search,3,2,1),g.num DESC LIMIT @limit OFFSET @offset
                """,
                new { terms, ceiling, limit, offset }).Select(Parse).ToList();
        }
        catch (SqliteException error) when (IsQueryError(error))
        {
            throw new FormatException("Invalid FTS5 expression.", error);
        }
    }

    // SQLite reports FTS5 parser failures under the general SQLITE_ERROR code.
    private static bool IsQueryError(SqliteException error)
    {
        if (error.SqliteErrorCode != 1)
            return false;
        string message = error.Message;
        if (message.Contains("fts5: syntax error", StringComparison.Ordinal))
            return true;
        return message.Contains("fts5: parser stack overflow", StringComparison.Ordinal)
            || message.Contains("unterminated string", StringComparison.Ordinal)
            || message.Contains("no such column:", StringComparison.Ordinal)
            || message.Contains("expected integer, got", StringComparison.Ordinal);
    }

    private const string VisibleEdges = """
        FROM graph_edges e JOIN graph_visible v
        ON v.id=CASE WHEN e.source=@id THEN e.target ELSE e.source END
        WHERE (e.source=@id OR e.target=@id)
        AND NOT EXISTS(SELECT 1 FROM json_each(v.data,'$.Sources') WHERE value>@ceiling)
        ORDER BY e.source=@id DESC,e.rowid
        """;

    public List<MemoryRelationship> Neighbours(string id, long ceiling) =>
        db.Query<MemoryRelationship>(
            $"""
            SELECT e.source AS Source,e.target AS Target,e.kind AS Kind,e.label AS Label
            {VisibleEdges} LIMIT 64
            """,
            new { id, ceiling }).ToList();

    public IEnumerable<MemoryNeighbour> NeighbourSummaries(string id, long ceiling) =>
        db.Stream<MemoryNeighbour>(
            $"""
            SELECT v.id AS Id,json_extract(v.data,'$.Body.Title') AS Title,
                json_extract(v.data,'$.Body.Description') AS Description,
                CASE WHEN e.source=@id THEN 'out' ELSE 'in' END AS Direction,
                e.kind AS Kind,e.label AS Relationship
            {VisibleEdges}
            """,
            new { id, ceiling });

    public void Connect(MemoryRelationship edge)
    {
        if (!edge.Valid())
            throw new InvalidOperationException("invalid_relationship");
        db.Execute(
            """
            INSERT INTO graph_edges VALUES(@Source,@Target,@Kind,@Label)
            ON CONFLICT(source,target,kind) DO UPDATE SET label=@Label
            """,
            edge);
    }

    public void Expose(string run, string id) => db.Execute(
        "INSERT OR IGNORE INTO graph_known VALUES(@run,@id)",
        new { run, id });

    public void ExposeRecent(string run, string[] addresses) => db.Execute(
        """
        INSERT OR IGNORE INTO graph_known(run,id)
        SELECT @run,n.id FROM json_each(@ids) j JOIN graph_nodes n ON n.id=j.value
        """,
        new { run, ids = JsonSerializer.Serialize(addresses) });

    public bool Known(string run, string id) => db.Scalar<long>(
        "SELECT EXISTS(SELECT 1 FROM graph_known WHERE run=@run AND id=@id)",
        new { run, id }) != 0;

    public void Track(string run, string operation, string digest, MemoryRange page) => db.Execute(
        """
        INSERT OR IGNORE INTO graph_bodies(
            run,operation,digest,id,revision,part_start,part_end,body_length)
        VALUES(@run,@operation,@digest,@Id,@Revision,@Start,@End,@Length)
        """,
        new { run, operation, digest, page.Id, page.Revision, page.Start, page.End, page.Length });

    public void Present(string run, IReadOnlyDictionary<string, string> results)
    {
        db.Execute("UPDATE graph_bodies SET present=0 WHERE run=@run", new { run });
        foreach ((string operation, string digest) in results)
            db.Execute(
                """
                UPDATE graph_bodies SET present=1, delivered=1
                WHERE run=@run AND operation=@operation AND digest=@digest
                """,
                new { run, operation, digest });
        foreach (Seen body in Complete(run, null))
            db.Execute(
                """
                INSERT INTO graph_reads VALUES(@run,@Id,@Revision)
                ON CONFLICT(run,id) DO UPDATE SET revision=excluded.revision
                WHERE excluded.revision>graph_reads.revision
                """,
                new { run, body.Id, body.Revision });
    }

    public bool Present(string run, GraphMemory node) =>
        Complete(run, node.Id).Any(body => body.Revision == node.Revision);

    // Edit receipts span prompts. Suppress a repeat read only for a complete current prompt.
    private IEnumerable<Seen> Complete(string run, string? current)
    {
        const string sql = """
            SELECT id,revision,part_start AS Start,part_end AS End,body_length AS Length
            FROM graph_bodies b WHERE run=@run AND delivered=1
                AND ((@current=id AND present=1) OR (@current IS NULL AND NOT EXISTS(
                    SELECT 1 FROM graph_reads r WHERE r.run=b.run AND r.id=b.id
                        AND r.revision>=b.revision)))
            ORDER BY part_start
            """;
        List<MemoryRange> pages = db.Query<MemoryRange>(sql, new { run, current });
        foreach (IGrouping<(string Id, long Revision, long Length), MemoryRange> group
            in pages.GroupBy(p => (p.Id, p.Revision, p.Length)))
        {
            long end = 0;
            foreach (MemoryRange page in group)
            {
                if (page.Start > end)
                    break;
                end = Math.Max(end, page.End);
            }
            if (end == group.Key.Length)
                yield return new(group.Key.Id, group.Key.Revision);
        }
    }

    public List<string> Consulted(string run) => db.Query<string>(
        "SELECT DISTINCT id FROM graph_bodies WHERE run=@run AND delivered=1",
        new { run }).ToList();

    public void Access(string run, string operation, string method, int matches) => db.Execute(
        "INSERT OR IGNORE INTO graph_access VALUES(@run,@operation,@method,@matches)",
        new { run, operation, method, matches });

    public Dictionary<string, long> Reads(string run) =>
        db.Query<Seen>("SELECT id,revision FROM graph_reads WHERE run=@run", new { run })
            .ToDictionary(r => r.Id, r => r.Revision);

    public bool InUse(string id) => db.Scalar<long>(
        """
        SELECT EXISTS(SELECT 1 FROM graph_reads r JOIN runs u ON r.run=u.id
            JOIN brain_inbox b ON b.run=u.id
            WHERE r.id=@id AND b.state IN ('running','queued') AND instr(b.event,' ')=0)
            OR EXISTS(SELECT 1 FROM brain_promises WHERE state!='released')
            OR EXISTS(SELECT 1 FROM graph_versions g JOIN graph_nodes n USING(id,revision)
            JOIN json_each(g.data,'$.Sources') j JOIN dialogue_turns d ON d.seq=j.value
            JOIN brain_inbox b ON b.event=d.event WHERE g.id=@id AND b.remember=1)
            OR EXISTS(SELECT 1 FROM graph_versions g JOIN graph_nodes n USING(id,revision)
            JOIN json_each(g.data,'$.Sources') j
            JOIN dialogue_turns d ON d.seq=j.value JOIN focus_episodes e USING(event)
            JOIN focus_pins p ON p.focus=e.focus JOIN brain_inbox b ON b.event=p.event
            WHERE g.id=@id AND p.archived=0 AND b.state='running')
        """,
        new { id }) != 0;

    public long NextMemoryNumber() => db.Scalar<long>("SELECT number FROM next_memory_number");

    public void Save(GraphMemory node, long[]? direct = null)
    {
        int changed = db.Execute(
            """
            INSERT INTO graph_nodes(id,revision,created) VALUES(@Id,@Revision,@Created)
            ON CONFLICT(id) DO UPDATE SET revision=@Revision
            WHERE redirect IS NULL AND revision+1=@Revision
            """,
            new { node.Id, node.Revision, node.Created });
        if (changed != 1)
            throw new InvalidOperationException("graph_conflict");
        GraphMemory version = node with { Body = node.Body with { Links = null } };
        db.Execute(
            "INSERT INTO graph_versions VALUES(@Id,@Revision,@data)",
            new { node.Id, node.Revision, data = JsonSerializer.Serialize(version) });
        RemoveIndex(node.Id);
        IndexRelationships(node, direct ?? node.Sources);
        db.Execute(
            """
            INSERT INTO graph_search(rowid,title,description,content)
            SELECT rowid,@Title,@Description,@Content FROM graph_nodes WHERE id=@Id
            """,
            new { node.Id, node.Body.Title, node.Body.Description, node.Body.Content });
    }

    private void IndexRelationships(GraphMemory node, long[] direct)
    {
        db.Execute("DELETE FROM graph_edges WHERE source=@Id AND kind='semantic'", new { node.Id });
        foreach (MemoryArc link in node.Body.Links ?? [])
            Connect(new(node.Id, link.Id, "semantic", link.Description));
        foreach (long sequence in direct)
        {
            if (Find(GraphMemory.Address(sequence), long.MaxValue) is { } source
                && source.Id != node.Id)
                Connect(new(node.Id, source.Id, "provenance", "source of summary"));
        }
    }

    private void RemoveIndex(string id) => db.Execute(
        "DELETE FROM graph_search WHERE rowid=(SELECT rowid FROM graph_nodes WHERE id=@id)",
        new { id });

    public void Retire(string id, string destination, long now)
    {
        RemoveIndex(id);
        db.Execute(
            """
            INSERT OR IGNORE INTO graph_edges
            SELECT @destination,target,kind,label FROM graph_edges
            WHERE source=@id AND target<>@destination;
            INSERT OR IGNORE INTO graph_edges
            SELECT source,@destination,kind,label FROM graph_edges
            WHERE target=@id AND source<>@destination;
            DELETE FROM graph_edges WHERE source=@id OR target=@id;
            """,
            new { id, destination });
        db.Execute(
            "UPDATE graph_nodes SET redirect=@destination,retired=@now WHERE id=@id",
            new { id, destination, now });
    }

    public void Collect(long now)
    {
        foreach (Retired row in db.Query<Retired>(
            """
            SELECT id,created,retired AS Stamp FROM graph_nodes
            WHERE retired IS NOT NULL AND purged IS NULL ORDER BY retired LIMIT 64
            """))
        {
            if (!GraphMemory.Expired(row.Created, row.Stamp, now) || InUse(row.Id))
                continue;
            db.Execute("DELETE FROM graph_versions WHERE id=@Id", new { row.Id });
            db.Execute("UPDATE graph_nodes SET purged=@now WHERE id=@Id", new { row.Id, now });
        }
    }

    public string? Receipt(string run, string operation, string digest) => db.Scalar<string>(
        """
        SELECT CASE WHEN digest=@digest THEN result ELSE '' END FROM graph_writes
        WHERE run=@run AND operation=@operation
        """,
        new { run, operation, digest });

    public void Record(string run, string operation, string digest, string result) => db.Execute(
        "INSERT INTO graph_writes VALUES(@run,@operation,@digest,@result)",
        new { run, operation, digest, result });

    private sealed record Seen(string Id, long Revision);

    private sealed record Retired(string Id, long Created, long Stamp);
}
