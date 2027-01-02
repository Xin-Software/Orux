namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeContexts()
    {
        writer.Execute(
            """
            CREATE TABLE contexts(id TEXT PRIMARY KEY,parent TEXT,period INTEGER
                NOT NULL DEFAULT 1,error TEXT);
            CREATE TABLE revisions(id INTEGER PRIMARY KEY
                AUTOINCREMENT,schema_text TEXT NOT NULL,value TEXT NOT NULL);
            CREATE TABLE context_values(context TEXT REFERENCES
                contexts(id),name TEXT,baseline INTEGER,current INTEGER REFERENCES
                revisions(id),PRIMARY KEY(context,name));
            CREATE INDEX context_parent ON contexts(parent);
            CREATE INDEX baseline_refs ON context_values(baseline);
            CREATE INDEX current_refs ON context_values(current);
            CREATE TABLE reconciled(source TEXT,period INTEGER,destination
                TEXT,error TEXT,PRIMARY KEY(source,period));
            """);
        foreach (string action in new[] { "DELETE", "UPDATE" })
            writer.Execute(
                $"""
                CREATE TRIGGER reclaim_{action} AFTER {action} ON context_values
                BEGIN
                    DELETE FROM revisions WHERE id IN (OLD.current,OLD.baseline)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE current=revisions.id)
                    AND NOT EXISTS (SELECT 1 FROM context_values WHERE baseline=revisions.id);
                END;
                """);
    }

    private void InitializeConversation()
    {
        writer.Execute(
            """
            CREATE INDEX dialogue_position
                ON dialogue_turns(thread,route,position);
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
    }

    private void InitializeDocumentGraph()
    {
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
            CREATE TRIGGER index_document_edge AFTER INSERT ON document_versions BEGIN
                INSERT INTO document_edges SELECT * FROM document_adjacency
                    WHERE src=NEW.id AND rev=NEW.revision;
            END;
            """);
    }

    private void InitializeDocumentStore() => writer.Execute(
        """
        CREATE TABLE document_types(
            owner TEXT, name TEXT, version INTEGER, definition TEXT NOT NULL,
            PRIMARY KEY(owner,name,version)
        );
        CREATE TABLE documents(
            rowid INTEGER PRIMARY KEY, id TEXT UNIQUE, owner TEXT NOT NULL,
            run TEXT NOT NULL REFERENCES runs(id),
            name TEXT NOT NULL, revision INTEGER NOT NULL, hash TEXT NOT NULL,
            personal INTEGER NOT NULL
        );
        CREATE INDEX document_sources ON documents(owner,run);
        CREATE TABLE document_versions(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, revision INTEGER,
            version INTEGER NOT NULL, payload TEXT NOT NULL, links TEXT NOT NULL,
            created TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP, PRIMARY KEY(id,revision)
        );
        CREATE TABLE learned_documents(
            id TEXT,revision INTEGER,activation TEXT REFERENCES brain_inbox(event),
            evidence TEXT NOT NULL,batch TEXT NOT NULL,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE INDEX learned_batches ON learned_documents(activation,batch);
        CREATE TABLE learning_receipts(
            activation TEXT REFERENCES brain_inbox(event), operation TEXT NOT NULL,
            digest TEXT NOT NULL,PRIMARY KEY(activation,operation)
        );
        CREATE TABLE learning_reads(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        );
        CREATE TABLE learned_types(
            name TEXT PRIMARY KEY,origin TEXT REFERENCES brain_inbox(event)
        );
        CREATE VIRTUAL TABLE document_search USING fts5(content);
        CREATE TABLE document_exact(
            id TEXT REFERENCES documents(id) ON DELETE CASCADE, value TEXT, PRIMARY KEY(id,value)
        );
        CREATE INDEX exact_values ON document_exact(value,id);
        CREATE TABLE memory_presentations(
            run TEXT REFERENCES runs(id),id TEXT,revision INTEGER,bytes INTEGER,
            PRIMARY KEY(run,id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE memory_terms(
            word TEXT,phrase TEXT,id TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(word,phrase,id)) WITHOUT ROWID;
        CREATE INDEX terms_by_document ON memory_terms(id);
        CREATE TABLE memory_challenges(
            target TEXT REFERENCES documents(id) ON DELETE CASCADE,
            source TEXT REFERENCES documents(id) ON DELETE CASCADE,
            PRIMARY KEY(target,source)) WITHOUT ROWID;
        CREATE INDEX challenges_by_source ON memory_challenges(source);
        CREATE TRIGGER invalidate_memory AFTER UPDATE OF revision ON documents
        BEGIN
            DELETE FROM memory_terms WHERE id=NEW.id;
            DELETE FROM memory_challenges WHERE source=NEW.id;
        END;
        CREATE TABLE document_embeddings(
            id TEXT PRIMARY KEY REFERENCES documents(id) ON DELETE CASCADE,
            revision INTEGER NOT NULL, hash TEXT NOT NULL, model TEXT NOT NULL,
            input TEXT NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, vector TEXT
        );
        """);

    private void InitializeDialogueSearch()
    {
        writer.Execute(
            """
            CREATE VIEW dialogue_source AS
                SELECT d.seq,b.message,b.reply FROM dialogue_turns d
                JOIN brain_inbox b USING(event);
            CREATE VIRTUAL TABLE dialogue_search USING fts5(
                message,reply,content='dialogue_source',content_rowid='seq');
            CREATE TRIGGER index_dialogue AFTER INSERT ON dialogue_turns BEGIN
                INSERT INTO dialogue_search(rowid,message,reply)
                SELECT NEW.seq,message,reply FROM brain_inbox WHERE event=NEW.event;
            END;
            """);
    }

    private void InitializeReferences() => writer.Execute(
        """
        CREATE TABLE approved_references(
            id TEXT,revision INTEGER,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES document_versions(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        CREATE TABLE reference_reads(
            run TEXT REFERENCES runs(id),root TEXT REFERENCES runs(id),id TEXT,
            revision INTEGER,retrieved TEXT,released INTEGER,
            PRIMARY KEY(run,id,revision)
        ) WITHOUT ROWID;
        CREATE INDEX reference_roots ON reference_reads(root,id,revision);
        CREATE TABLE reference_citations(
            id TEXT,revision INTEGER,citations TEXT,PRIMARY KEY(id,revision),
            FOREIGN KEY(id,revision) REFERENCES learned_documents(id,revision) ON DELETE CASCADE
        ) WITHOUT ROWID;
        """);
}
