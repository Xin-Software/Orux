namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeContexts()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS contexts(id TEXT PRIMARY KEY,parent TEXT,period INTEGER
                NOT NULL DEFAULT 1,error TEXT);
            CREATE TABLE IF NOT EXISTS revisions(id INTEGER PRIMARY KEY
                AUTOINCREMENT,schema_text TEXT NOT NULL,value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS context_values(context TEXT REFERENCES
                contexts(id),name TEXT,baseline INTEGER,current INTEGER REFERENCES
                revisions(id),PRIMARY KEY(context,name));
            CREATE INDEX IF NOT EXISTS context_parent ON contexts(parent);
            CREATE INDEX IF NOT EXISTS baseline_refs ON context_values(baseline);
            CREATE INDEX IF NOT EXISTS current_refs ON context_values(current);
            CREATE TEMP TABLE retired_contexts(id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS reconciled(source TEXT,period INTEGER,destination
                TEXT,error TEXT,PRIMARY KEY(source,period));
            """);
        foreach (string action in new[] { "DELETE", "UPDATE" })
            writer.Execute(
                $"""
                CREATE TRIGGER IF NOT EXISTS reclaim_{action} AFTER {action} ON context_values
                BEGIN
                    DELETE FROM revisions WHERE id IN (OLD.current,OLD.baseline)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE current=revisions.id)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE baseline=revisions.id);
                END;
                """);
    }

    private void InitializeConversation() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='work_drafts'") != null)
                return false;
            writer.Execute(
                """
                CREATE INDEX IF NOT EXISTS dialogue_position
                    ON dialogue_turns(thread,route,position);
                WITH ranked AS (
                    SELECT seq,row_number() OVER(PARTITION BY thread,route ORDER BY seq) AS n
                    FROM dialogue_turns
                )
                UPDATE dialogue_turns SET position=(SELECT n FROM ranked WHERE
                    seq=dialogue_turns.seq)
                WHERE position IS NULL;
                CREATE TRIGGER position_dialogue AFTER INSERT ON dialogue_turns BEGIN
                    UPDATE dialogue_turns SET position=(
                        SELECT coalesce(max(position),0)+1 FROM dialogue_turns
                        WHERE thread=NEW.thread AND route IS NEW.route
                    ) WHERE seq=NEW.seq;
                END;
                CREATE TABLE work_drafts(
                    run TEXT PRIMARY KEY,body TEXT NOT NULL,expected INTEGER NOT NULL,route TEXT);
                CREATE TABLE work_checkpoints(
                    seq INTEGER PRIMARY KEY REFERENCES dialogue_turns(seq) ON DELETE CASCADE,
                    thread TEXT NOT NULL,route TEXT,body TEXT NOT NULL);
                CREATE INDEX work_scope ON work_checkpoints(thread,route,seq);
                CREATE TRIGGER abandon_draft AFTER UPDATE OF state ON brain_inbox
                WHEN NEW.state NOT IN ('running','handled') BEGIN
                    DELETE FROM work_drafts WHERE run=OLD.run;
                END;
                """);
            return true;
        });

    private void InitializeDocumentGraph()
    {
        if (writer.Scalar("SELECT 1 FROM sqlite_master WHERE name='document_edges'") != null)
            return;
        writer.Execute(
            """
            CREATE TABLE document_edges(
                src TEXT REFERENCES documents(id) ON DELETE CASCADE,
                rev INTEGER,dst TEXT REFERENCES documents(id) ON DELETE CASCADE,
                target_rev INTEGER,kind TEXT,PRIMARY KEY(src,rev,dst,kind));
            CREATE INDEX incoming_document ON document_edges(dst,target_rev,kind);
            CREATE VIEW document_adjacency AS
                SELECT v.id src,v.revision rev,d.id dst,d.revision target_rev,
                       json_extract(j.value,'$.Kind') kind
                FROM document_versions v JOIN json_each(v.links) j
                JOIN documents d ON d.id=json_extract(j.value,'$.Id');
            INSERT INTO document_edges SELECT a.* FROM document_adjacency a
                JOIN documents d ON a.src=d.id AND a.rev=d.revision;
            CREATE TRIGGER index_document_edge AFTER INSERT ON document_versions BEGIN
                INSERT INTO document_edges SELECT * FROM document_adjacency
                    WHERE src=NEW.id AND rev=NEW.revision;
            END;
            """);
    }

    private void InitializeDocumentStore() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS document_types(
            owner TEXT, name TEXT, version INTEGER, definition TEXT NOT NULL,
            PRIMARY KEY(owner,name,version)
        );
        CREATE TABLE IF NOT EXISTS documents(
            rowid INTEGER PRIMARY KEY, id TEXT UNIQUE, owner TEXT NOT NULL,
            run TEXT NOT NULL REFERENCES runs(id),
            name TEXT NOT NULL, revision INTEGER NOT NULL, hash TEXT NOT NULL,
            personal INTEGER NOT NULL
        );
        CREATE INDEX IF NOT EXISTS document_sources ON documents(owner,run);
        CREATE TABLE IF NOT EXISTS document_versions(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, revision INTEGER,
            version INTEGER NOT NULL, payload TEXT NOT NULL, links TEXT NOT NULL,
            created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, PRIMARY KEY(id,revision)
        );
        CREATE TABLE IF NOT EXISTS learned_documents(
            id TEXT,revision INTEGER,activation TEXT REFERENCES brain_inbox(event),
            evidence TEXT NOT NULL,batch TEXT NOT NULL,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE INDEX IF NOT EXISTS learned_batches ON learned_documents(activation,batch);
        CREATE TABLE IF NOT EXISTS learning_receipts(
            activation TEXT REFERENCES brain_inbox(event), operation TEXT NOT NULL,
            digest TEXT NOT NULL,PRIMARY KEY(activation,operation)
        );
        CREATE TABLE IF NOT EXISTS learning_reads(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE TABLE IF NOT EXISTS learned_types(
            name TEXT PRIMARY KEY,origin TEXT REFERENCES brain_inbox(event)
        );
        CREATE VIRTUAL TABLE IF NOT EXISTS document_search USING fts5(content);
        CREATE TABLE IF NOT EXISTS document_exact(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, value TEXT, PRIMARY KEY(id,value)
        );
        CREATE INDEX IF NOT EXISTS exact_values ON document_exact(value,id);
        CREATE TABLE IF NOT EXISTS memory_presentations(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,bytes INTEGER,
            PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS memory_terms(
            word TEXT,phrase TEXT,id TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(word,phrase,id)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS terms_by_document ON memory_terms(id);
        CREATE TABLE IF NOT EXISTS memory_challenges(
            target TEXT REFERENCES documents(id) ON DELETE CASCADE,
            source TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(target,source)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS challenges_by_source ON memory_challenges(source);
        CREATE TRIGGER IF NOT EXISTS invalidate_memory AFTER UPDATE OF revision ON documents
        BEGIN
            DELETE FROM memory_terms WHERE id=NEW.id;
            DELETE FROM memory_challenges WHERE source=NEW.id;
        END;
        CREATE TABLE IF NOT EXISTS document_embeddings(
            id TEXT PRIMARY KEY REFERENCES documents(id) ON DELETE CASCADE,
            revision INTEGER NOT NULL, hash TEXT NOT NULL, model TEXT NOT NULL,
            input TEXT NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, vector TEXT
        );
        """);

    private void InitializeDialogueSearch() => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM sqlite_master WHERE name='dialogue_search'") != null)
                return false;
            writer.Execute(
                """
                CREATE VIEW dialogue_source AS
                    SELECT d.seq,b.message,b.reply FROM dialogue_turns d
                    JOIN brain_inbox b USING(event);
                CREATE VIRTUAL TABLE dialogue_search USING fts5(
                    message,reply,content='dialogue_source',content_rowid='seq');
                INSERT INTO dialogue_search(dialogue_search) VALUES('rebuild');
                CREATE TRIGGER index_dialogue AFTER INSERT ON dialogue_turns BEGIN
                    INSERT INTO dialogue_search(rowid,message,reply)
                    SELECT NEW.seq,message,reply FROM brain_inbox WHERE event=NEW.event;
                END;
                """);
            return true;
        });

    private void InitializeReferences() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS approved_references(
            id TEXT,revision INTEGER,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS reference_reads(
            run TEXT REFERENCES runs(id),root TEXT REFERENCES runs(id),id TEXT,
            revision INTEGER,retrieved TEXT,released INTEGER,
            PRIMARY KEY(run,id,revision)
        ) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS reference_roots ON reference_reads(root,id,revision);
        CREATE TABLE IF NOT EXISTS reference_citations(
            id TEXT,revision INTEGER,citations TEXT,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES learned_documents(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        """);
}
