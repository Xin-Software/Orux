namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private const string ForecastView = """
        CREATE TABLE IF NOT EXISTS forecast_links(
            id TEXT PRIMARY KEY REFERENCES brain_promises(id),call TEXT,child TEXT,
            rejected INTEGER NOT NULL DEFAULT 0,reported INTEGER
        );
        CREATE INDEX IF NOT EXISTS forecast_call ON forecast_links(call);
        CREATE TABLE IF NOT EXISTS forecast_intentions(
            id TEXT PRIMARY KEY REFERENCES brain_promises(id) ON DELETE CASCADE,
            digest TEXT NOT NULL,matched INTEGER
        );
        CREATE TEMP VIEW action_observations AS
        SELECT p.id,c.id AS call,json_extract(p.proposal,'$.action.key') AS task_key,
            f.child,coalesce(f.reported,x.exit_code) AS exit_code,f.reported,x.error,
            CASE t.matched WHEN 1 THEN 'same' WHEN 0 THEN 'different' END AS command_comparison,
            CASE
                WHEN f.child IS NOT NULL THEN r.state
                WHEN f.rejected THEN 'not_admitted'
                WHEN f.reported IS NOT NULL THEN 'completed'
                WHEN a.state='uncertain' AND x.call IS NULL THEN 'uncertain'
                WHEN f.call IS NULL THEN CASE
                    WHEN a.state IN ('completed','failed','cancelled') THEN 'not_admitted'
                    ELSE 'pending' END
                WHEN json_extract(p.proposal,'$.action.target')='effect' THEN 'unreported'
                WHEN x.call IS NULL THEN c.status
                WHEN json_extract(p.proposal,'$.action.key') IS NOT NULL THEN 'not_admitted'
                WHEN x.exit_code IS NULL THEN 'uncertain'
                ELSE 'completed'
            END AS state
        FROM brain_promises p
        JOIN forecast_links f ON f.id=p.id
        JOIN runs a ON a.id=p.source
        LEFT JOIN forecast_intentions t ON t.id=p.id
        LEFT JOIN local_calls c ON c.id=f.call AND c.run=p.source
        LEFT JOIN process_results x ON x.call=c.id
        LEFT JOIN runs r ON r.id=f.child;
        """;

    private void InitializeMemoryStore()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS operator_memories(
                id INTEGER PRIMARY KEY,
                run TEXT NOT NULL UNIQUE REFERENCES runs(id),
                revision INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS memory_revisions(
                memory INTEGER NOT NULL REFERENCES operator_memories(id),
                revision INTEGER NOT NULL,
                document TEXT NOT NULL CHECK(json_valid(document)),
                created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(memory,revision)
            );
            CREATE VIRTUAL TABLE IF NOT EXISTS memory_search USING fts5(content);
            """);
    }

    private void InitializeMemoryGraph() => writer.Write(
        () =>
        {
            writer.Execute(
                """
                CREATE TABLE IF NOT EXISTS exchange_links(
                    newer INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    older INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    kind TEXT NOT NULL,origin TEXT NOT NULL,active INTEGER NOT NULL,
                    CHECK(newer>older),PRIMARY KEY(newer,older,kind));
                CREATE INDEX IF NOT EXISTS incoming_exchange ON exchange_links(older,kind,newer);
                CREATE TABLE IF NOT EXISTS relationship_changes(
                    item TEXT,newer INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    older INTEGER REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    previous TEXT,kind TEXT,run TEXT,PRIMARY KEY(item,newer,older));
                CREATE TABLE IF NOT EXISTS graph_cursor(id INTEGER PRIMARY KEY,seq INTEGER);
                INSERT OR IGNORE INTO graph_cursor VALUES(1,0);
                CREATE INDEX IF NOT EXISTS followup_origin ON followup_subjects(source);
                CREATE INDEX IF NOT EXISTS episode_event ON focus_episodes(event);
                """);
            InitializeRelationshipHistory();
            InitializeDocumentGraph();
            while (indexLinks())
            {
                // Complete the initial projection in bounded batches.
            }
            return true;
        });

    private void InitializeRelationshipHistory()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='relationship_reviews'") != null)
            return;
        writer.Execute(
            """
            CREATE TABLE relationship_reviews(
                item TEXT,newer INTEGER,older INTEGER,revision INTEGER,
                confidence INTEGER CHECK(confidence BETWEEN 0 AND 100),
                basis TEXT,evidence TEXT,created INTEGER,
                PRIMARY KEY(newer,older,revision),UNIQUE(item,newer,older),
                FOREIGN KEY(item,newer,older) REFERENCES relationship_changes(item,newer,older)
                    ON DELETE CASCADE);
            INSERT INTO relationship_reviews(item,newer,older,revision)
                SELECT item,newer,older,
                    row_number() OVER(PARTITION BY newer,older ORDER BY rowid)
                FROM relationship_changes;
            CREATE TRIGGER record_relationship AFTER INSERT ON relationship_changes BEGIN
                INSERT INTO relationship_reviews(item,newer,older,revision,created)
                SELECT NEW.item,NEW.newer,NEW.older,coalesce(max(revision),0)+1,unixepoch()
                FROM relationship_reviews WHERE newer=NEW.newer AND older=NEW.older;
            END;
            """);
    }

    private void InitializeLearning() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_beliefs(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),topic TEXT NOT NULL,
            events TEXT NOT NULL,decision TEXT
        );
        CREATE INDEX IF NOT EXISTS belief_topic ON brain_beliefs(topic);
        UPDATE brain_beliefs SET topic=lower(topic) WHERE topic!=lower(topic);
        UPDATE brain_beliefs SET decision='superseded'
        WHERE decision='approved' AND rowid NOT IN (
            SELECT max(rowid) FROM brain_beliefs WHERE decision='approved' GROUP BY topic
        );
        """);

    private void InitializePromiseStore() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_promises(
            id TEXT PRIMARY KEY,thread TEXT NOT NULL,source TEXT NOT NULL,
            proposal TEXT NOT NULL,created TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'open',delivery TEXT,closed TEXT,
            observation TEXT,observed TEXT,evaluation TEXT,evaluated TEXT
        );
        CREATE INDEX IF NOT EXISTS promise_source ON brain_promises(source);
        CREATE INDEX IF NOT EXISTS promise_pending ON brain_promises(observation)
            WHERE state!='released' AND observation IS NULL;
        """ + ForecastView);
}
