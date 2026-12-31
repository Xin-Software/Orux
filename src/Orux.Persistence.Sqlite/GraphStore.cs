using Orux.Application.Exploration;
using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed class GraphStore(SqliteWriteContext db) : IGraphStore
{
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

    public List<GraphMemory> Search(string terms, long ceiling, int limit)
    {
        if (terms.Length == 0 || limit <= 0)
            return [];
        return db.Query<string>(
            """
            SELECT g.data FROM graph_search f JOIN graph_visible g ON g.num=f.rowid
            WHERE graph_search MATCH @terms
            AND NOT EXISTS(SELECT 1 FROM json_each(g.data,'$.Sources') WHERE value>@ceiling)
            ORDER BY bm25(graph_search,3,2,1),g.num DESC LIMIT @limit
            """,
            new { terms, ceiling, limit }).Select(Parse).ToList();
    }

    public Dictionary<string, long> Reads(string run) =>
        db.Query<Seen>("SELECT id,revision FROM graph_reads WHERE run=@run", new { run })
            .ToDictionary(r => r.Id, r => r.Revision);

    public void Read(string run, GraphMemory node) => db.Execute(
        "INSERT OR REPLACE INTO graph_reads VALUES(@run,@Id,@Revision)",
        new { run, node.Id, node.Revision });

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

    public void Save(GraphMemory node)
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
        db.Execute(
            "INSERT INTO graph_versions VALUES(@Id,@Revision,@data)",
            new { node.Id, node.Revision, data = JsonSerializer.Serialize(node) });
        RemoveIndex(node.Id);
        db.Execute(
            """
            INSERT INTO graph_search(rowid,title,description,content)
            SELECT rowid,@Title,@Description,@Content FROM graph_nodes WHERE id=@Id
            """,
            new { node.Id, node.Body.Title, node.Body.Description, node.Body.Content });
    }

    private void RemoveIndex(string id) => db.Execute(
        "DELETE FROM graph_search WHERE rowid=(SELECT rowid FROM graph_nodes WHERE id=@id)",
        new { id });

    public void Retire(string id, string destination, long now)
    {
        RemoveIndex(id);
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
