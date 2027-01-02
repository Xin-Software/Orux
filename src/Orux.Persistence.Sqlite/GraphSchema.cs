namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeGraph() => writer.Execute(
        """
        CREATE TABLE conversation_slots(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),seq INTEGER UNIQUE NOT NULL);
        CREATE TABLE conversation_summaries(
            thread TEXT NOT NULL,id TEXT PRIMARY KEY REFERENCES graph_nodes(id));
        CREATE INDEX summary_thread ON conversation_summaries(thread);
        CREATE TABLE conversation_calls(
            run TEXT REFERENCES runs(id),visit TEXT,round INTEGER,position INTEGER,
            body TEXT NOT NULL, PRIMARY KEY(run,visit,round,position));
        CREATE TABLE graph_nodes(
            id TEXT PRIMARY KEY, revision INTEGER NOT NULL, created INTEGER NOT NULL,
            redirect TEXT REFERENCES graph_nodes(id), retired INTEGER, purged INTEGER);
        CREATE INDEX graph_number ON graph_nodes(CAST(substr(id,2) AS INTEGER))
            WHERE id GLOB 'm[0-9]*';
        -- Dialogue reserves its number before capture. Retired nodes keep their numbers.
        CREATE VIEW next_memory_number AS
            SELECT 1 + max(
                coalesce((SELECT max(seq) FROM conversation_slots),0),
                coalesce((SELECT max(seq) FROM dialogue_turns),0),
                coalesce((SELECT max(CAST(substr(id,2) AS INTEGER))
                    FROM graph_nodes WHERE id GLOB 'm[0-9]*'),0)) AS number;
        CREATE TABLE graph_versions(
            id TEXT REFERENCES graph_nodes(id), revision INTEGER, data TEXT NOT NULL,
            PRIMARY KEY(id,revision));
        CREATE VIRTUAL TABLE graph_search USING fts5(title,description,content);
        CREATE TABLE graph_reads(
            run TEXT REFERENCES runs(id), id TEXT REFERENCES graph_nodes(id), revision INTEGER,
            PRIMARY KEY(run,id));
        CREATE TABLE graph_writes(
            run TEXT REFERENCES runs(id), operation TEXT, digest TEXT, result TEXT,
            PRIMARY KEY(run,operation));
        CREATE TABLE graph_edges(
            source TEXT NOT NULL REFERENCES graph_nodes(id),
            target TEXT NOT NULL REFERENCES graph_nodes(id),
            kind TEXT NOT NULL CHECK(kind IN ('semantic','consultation','provenance')),
            label TEXT NOT NULL, CHECK(source<>target), PRIMARY KEY(source,target,kind));
        CREATE INDEX graph_incoming ON graph_edges(target,source);
        CREATE TABLE graph_known(
            run TEXT REFERENCES runs(id), id TEXT REFERENCES graph_nodes(id),
            PRIMARY KEY(run,id));
        CREATE TABLE graph_access(
            run TEXT REFERENCES runs(id), operation TEXT, method TEXT, matches INTEGER,
            PRIMARY KEY(run,operation));
        CREATE TABLE graph_bodies(
            run TEXT REFERENCES runs(id), operation TEXT, digest TEXT, id TEXT, revision INTEGER,
            present INTEGER NOT NULL DEFAULT 0, delivered INTEGER NOT NULL DEFAULT 0,
            part_start INTEGER NOT NULL, part_end INTEGER NOT NULL, body_length INTEGER NOT NULL,
            PRIMARY KEY(run,operation,id));
        CREATE VIEW eligible_exchanges AS
            SELECT d.seq,d.event,d.thread,b.run,b.message,b.reply
            FROM dialogue_turns d JOIN brain_inbox b USING(event)
            WHERE d.route IS NULL AND instr(d.event,' ')=0
            AND b.state='handled' AND b.run IS NOT NULL AND b.reply IS NOT NULL
            AND NOT EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
            AND NOT EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1);
        -- Store direct sources only. Resolve coverage for reads, including discovery boundaries.
        CREATE VIEW graph_resolved AS
            SELECT n.rowid AS num,n.id,
                CASE WHEN s.id IS NULL THEN v.data ELSE json_set(v.data,'$.Sources',json((
                    WITH RECURSIVE chain(id) AS (
                        SELECT n.id UNION
                        SELECT e.target FROM chain c JOIN graph_edges e ON e.source=c.id
                        JOIN conversation_summaries p ON p.id=e.target
                        -- Unary + keeps SQLite on the edge source index at each step.
                        WHERE +e.kind='provenance'
                    )
                    SELECT json_group_array(j.value ORDER BY j.value)
                    FROM chain c JOIN graph_nodes a USING(id)
                    JOIN graph_versions r USING(id,revision)
                    JOIN json_each(r.data,'$.Sources') j
                ))) END AS data
            FROM graph_nodes n
            JOIN graph_versions v USING(id,revision)
            LEFT JOIN conversation_summaries s USING(id)
            WHERE n.redirect IS NULL;
        CREATE VIEW graph_visible AS
            SELECT * FROM graph_resolved v WHERE NOT EXISTS (
                SELECT 1 FROM json_each(v.data,'$.Sources') j
                WHERE NOT EXISTS(SELECT 1 FROM eligible_exchanges e WHERE e.seq=j.value));
        """);
}
