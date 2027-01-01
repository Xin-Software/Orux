namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeExperimentalGraph() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS graph_nodes(
            id TEXT PRIMARY KEY, revision INTEGER NOT NULL, created INTEGER NOT NULL,
            redirect TEXT REFERENCES graph_nodes(id), retired INTEGER, purged INTEGER);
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
}
