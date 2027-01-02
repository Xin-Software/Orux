namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeGraph() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS conversation_slots(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),seq INTEGER UNIQUE NOT NULL);
        CREATE TABLE IF NOT EXISTS conversation_summaries(
            thread TEXT NOT NULL,id TEXT PRIMARY KEY REFERENCES graph_nodes(id));
        CREATE INDEX IF NOT EXISTS summary_thread ON conversation_summaries(thread);
        CREATE TABLE IF NOT EXISTS conversation_calls(
            run TEXT REFERENCES runs(id),visit TEXT,round INTEGER,position INTEGER,
            body TEXT NOT NULL, PRIMARY KEY(run,visit,round,position));
        CREATE TABLE IF NOT EXISTS graph_nodes(
            id TEXT PRIMARY KEY, revision INTEGER NOT NULL, created INTEGER NOT NULL,
            redirect TEXT REFERENCES graph_nodes(id), retired INTEGER, purged INTEGER);
        CREATE INDEX IF NOT EXISTS graph_number ON graph_nodes(CAST(substr(id,2) AS INTEGER))
            WHERE id GLOB 'm[0-9]*';
        -- Dialogue reserves its number before capture. Retired nodes keep their numbers.
        CREATE TEMP VIEW next_memory_number AS
            SELECT 1 + max(
                coalesce((SELECT max(seq) FROM conversation_slots),0),
                coalesce((SELECT max(seq) FROM dialogue_turns),0),
                coalesce((SELECT max(CAST(substr(id,2) AS INTEGER))
                    FROM graph_nodes WHERE id GLOB 'm[0-9]*'),0)) AS number;
        CREATE TABLE IF NOT EXISTS graph_versions(
            id TEXT REFERENCES graph_nodes(id), revision INTEGER, data TEXT NOT NULL,
            PRIMARY KEY(id,revision));
        CREATE VIRTUAL TABLE IF NOT EXISTS graph_search USING fts5(title,description,content);
        CREATE TABLE IF NOT EXISTS graph_reads(
            run TEXT REFERENCES runs(id), id TEXT REFERENCES graph_nodes(id), revision INTEGER,
            PRIMARY KEY(run,id));
        CREATE TABLE IF NOT EXISTS graph_writes(
            run TEXT REFERENCES runs(id), operation TEXT, digest TEXT, result TEXT,
            PRIMARY KEY(run,operation));
        CREATE TABLE IF NOT EXISTS graph_edges(
            source TEXT NOT NULL REFERENCES graph_nodes(id),
            target TEXT NOT NULL REFERENCES graph_nodes(id),
            kind TEXT NOT NULL CHECK(kind IN ('semantic','consultation','provenance')),
            label TEXT NOT NULL, CHECK(source<>target), PRIMARY KEY(source,target,kind));
        CREATE INDEX IF NOT EXISTS graph_incoming ON graph_edges(target,source);
        CREATE TABLE IF NOT EXISTS graph_known(
            run TEXT REFERENCES runs(id), id TEXT REFERENCES graph_nodes(id),
            PRIMARY KEY(run,id));
        CREATE TABLE IF NOT EXISTS graph_access(
            run TEXT REFERENCES runs(id), operation TEXT, method TEXT, matches INTEGER,
            PRIMARY KEY(run,operation));
        CREATE TABLE IF NOT EXISTS graph_bodies(
            run TEXT REFERENCES runs(id), operation TEXT, digest TEXT, id TEXT, revision INTEGER,
            present INTEGER NOT NULL DEFAULT 0, delivered INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY(run,operation,id));
        CREATE TEMP VIEW graph_visible AS
            SELECT n.rowid AS num,n.id,v.data FROM graph_nodes n
            JOIN graph_versions v USING(id,revision) WHERE n.redirect IS NULL
            AND NOT EXISTS (
                SELECT 1 FROM json_each(v.data,'$.Sources') j
                LEFT JOIN dialogue_turns d ON d.seq=j.value
                LEFT JOIN brain_inbox b ON b.event=d.event
                WHERE d.seq IS NULL OR d.route IS NOT NULL OR instr(d.event,' ')>0
                OR b.state IS NULL OR b.state!='handled' OR b.reply IS NULL OR b.run IS NULL
                OR EXISTS(SELECT 1 FROM dialogue_exclusions x WHERE x.event=d.event)
                OR EXISTS(SELECT 1 FROM operator_memories m WHERE m.run=b.run AND m.revision>1));
        """);

    // Older rows represent whole documents. Give them one complete unit of coverage.
    private void InitializePageRanges() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM pragma_table_info('graph_bodies') WHERE name='part_start'") != null)
                return false;
            writer.Execute(
                """
                ALTER TABLE graph_bodies ADD COLUMN part_start INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE graph_bodies ADD COLUMN part_end INTEGER NOT NULL DEFAULT 1;
                ALTER TABLE graph_bodies ADD COLUMN body_length INTEGER NOT NULL DEFAULT 1;
                """);
            return true;
        });

    // Upgrade clipped search entries once. Keep the graph bodies and their revisions intact.
    private void InitializeExchangeEvidence() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='exchange_evidence'") != null)
                return false;
            writer.Execute(
                """
                CREATE VIEW exchange_evidence AS
                    SELECT d.seq,b.message,b.reply,
                    (SELECT json_group_array(json_object(
                        'id',c.id,'name',c.tool,'status',c.status,
                        'availability',c.evidence_availability,
                        'result',json(c.result)) ORDER BY c.rowid)
                        FROM local_calls c WHERE c.run=b.run) AS Tools
                    FROM dialogue_turns d JOIN brain_inbox b USING(event);
                UPDATE graph_search AS f
                SET content=e.message||char(10)||e.reply||char(10)||e.Tools
                FROM graph_visible g JOIN exchange_evidence e ON g.id='m'||e.seq
                WHERE f.rowid=g.num AND length(f.content)=4096;
                """);
            return true;
        });
}
