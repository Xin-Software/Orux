namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeWorkflows()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS workflow_clock(tick INTEGER PRIMARY KEY AUTOINCREMENT);
            CREATE TABLE IF NOT EXISTS workflow_drafts(id TEXT PRIMARY KEY,revision INTEGER NOT
            NULL,basis TEXT,design TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS workflow_files(id TEXT PRIMARY KEY,version TEXT NOT NULL,path
            TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS workflow_revisions(version TEXT PRIMARY KEY,id TEXT NOT
            NULL,body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS procedure_trials(
                parent TEXT REFERENCES runs(id),binding TEXT,grant_id TEXT,creation INTEGER,
                PRIMARY KEY(parent,binding)
            );
            CREATE TABLE IF NOT EXISTS procedure_decisions(
                run TEXT PRIMARY KEY REFERENCES runs(id),workflow TEXT NOT NULL,
                grant_id TEXT NOT NULL,fingerprint TEXT NOT NULL,decision TEXT,version TEXT);
            CREATE TABLE IF NOT EXISTS pending_publications(
                id TEXT PRIMARY KEY,version TEXT,previous TEXT,revision INTEGER,design TEXT,
                author TEXT,rationale TEXT,evidence TEXT,created TEXT);
            CREATE TABLE IF NOT EXISTS managed_publications(
                id TEXT NOT NULL,version TEXT NOT NULL,previous TEXT NOT NULL,
                author TEXT NOT NULL,rationale TEXT NOT NULL,evidence TEXT NOT NULL,
                created TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS publication_target ON managed_publications(id,version);
            CREATE TABLE IF NOT EXISTS workflow_history(id TEXT NOT NULL,version TEXT NOT
            NULL,published TEXT NOT NULL,PRIMARY KEY(id,version));
            CREATE TABLE IF NOT EXISTS block_questions(id TEXT PRIMARY KEY,run TEXT REFERENCES
            runs(id),block TEXT,kind TEXT,title TEXT,description TEXT,options TEXT,state TEXT,answer
            TEXT,key TEXT,actor TEXT,created TEXT,expires TEXT,visit TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS activity_occurrences(run TEXT REFERENCES runs(id),visit TEXT
            PRIMARY KEY,block TEXT,title TEXT,number INTEGER,
                status TEXT NOT NULL DEFAULT 'running',result_case TEXT,behavior TEXT,outcomes TEXT
                NOT NULL DEFAULT '[]',
                started TEXT NOT NULL,updated TEXT NOT NULL,completed TEXT,duration REAL NOT NULL
                DEFAULT 0,
                activations INTEGER NOT NULL DEFAULT 0,provenance TEXT,binding TEXT,phases TEXT NOT
                NULL DEFAULT '{}');
            CREATE TABLE IF NOT EXISTS occurrence_evidence(visit TEXT REFERENCES
            activity_occurrences(visit),direction TEXT,port TEXT,
                availability TEXT NOT NULL,value TEXT,result_case TEXT NOT NULL,
                payload_id INTEGER REFERENCES evidence_payloads(id),PRIMARY
                KEY(visit,direction,port));
            CREATE TABLE IF NOT EXISTS evidence_payloads(
                id INTEGER PRIMARY KEY,run TEXT NOT NULL REFERENCES runs(id),
                digest BLOB NOT NULL,body TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS evidence_lookup ON evidence_payloads(run,digest);
            CREATE INDEX IF NOT EXISTS evidence_references
                ON occurrence_evidence(payload_id) WHERE payload_id IS NOT NULL;
            CREATE TRIGGER IF NOT EXISTS evidence_replaced
            AFTER UPDATE OF payload_id ON occurrence_evidence
            WHEN OLD.payload_id IS NOT NULL AND OLD.payload_id IS NOT NEW.payload_id
            BEGIN
                DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                    (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
            END;
            CREATE TRIGGER IF NOT EXISTS evidence_removed
            AFTER DELETE ON occurrence_evidence WHEN OLD.payload_id IS NOT NULL
            BEGIN
                DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                    (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
            END;
            CREATE TABLE IF NOT EXISTS block_values(run TEXT REFERENCES runs(id),name TEXT,value
            TEXT,PRIMARY KEY(run,name));
            """);
    }

    private void InitializeCheckouts() =>
        writer.Write(
            () =>
        {
            writer.Execute(
                """
                CREATE TABLE IF NOT EXISTS child_sessions(parent TEXT REFERENCES
                    sessions(id),name TEXT,session TEXT UNIQUE REFERENCES sessions(id),directory
                    TEXT,readonly INTEGER NOT NULL,closed INTEGER NOT NULL DEFAULT 0,PRIMARY
                    KEY(parent,name));
                CREATE TABLE IF NOT EXISTS checkouts(resource TEXT PRIMARY KEY,holder TEXT
                    REFERENCES runs(id),previous TEXT,generation INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE IF NOT EXISTS checkout_requests(root TEXT REFERENCES
                    runs(id),resource TEXT REFERENCES checkouts(resource),seen INTEGER,modified
                    INTEGER DEFAULT 0,PRIMARY KEY(root,resource));
                CREATE TABLE IF NOT EXISTS process_results(call TEXT PRIMARY KEY REFERENCES
                    local_calls(id),environment TEXT,workspace TEXT,access TEXT,exit_code
                    INTEGER,error TEXT);
                """);
            InitializeContexts();
            foreach (
                string root in writer.Session.Checkouts.InitializeCheckouts()
            )
                release(root);
            return 0;
        });

    private void InitializeInvocations() =>
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS invocations(
                child TEXT PRIMARY KEY REFERENCES runs(id), parent TEXT NOT NULL REFERENCES
                runs(id),
                root TEXT NOT NULL REFERENCES runs(id),depth INTEGER NOT NULL,visit TEXT NOT NULL,
                trace_span TEXT,tool INTEGER NOT NULL,bookmark TEXT NOT NULL,call_key TEXT NOT NULL,
                binding TEXT NOT NULL,contract TEXT NOT NULL,armed INTEGER NOT NULL DEFAULT 0,
                consumed INTEGER NOT NULL DEFAULT 0,model_attempt TEXT REFERENCES attempts(id),
                UNIQUE(parent,visit,call_key));
            CREATE INDEX IF NOT EXISTS invocation_root ON invocations(root);
            -- Delegation starts a lifetime tree but retains the original spending limits.
            CREATE TEMP VIEW run_lineage AS WITH RECURSIVE tree(ancestor,child) AS (
                SELECT id,id FROM runs UNION ALL SELECT ancestor,i.child FROM tree JOIN invocations
                i ON i.parent=tree.child
            ) SELECT ancestor,child FROM tree;
            CREATE TEMP VIEW run_tree AS WITH RECURSIVE tree(ancestor,child) AS (
                SELECT id,id FROM runs UNION ALL SELECT ancestor,i.child FROM tree JOIN invocations
                i ON i.parent=tree.child AND i.root<>i.child
            ) SELECT ancestor,child FROM tree;
            """);

    private void InitializeUsage() => writer.Write(
        () => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS attempts(
            id TEXT PRIMARY KEY, run TEXT NOT NULL REFERENCES runs(id),
            input_cap INTEGER NOT NULL, output_cap INTEGER NOT NULL, input INTEGER, output INTEGER,
            state TEXT NOT NULL,block TEXT,visit TEXT,started TEXT NOT NULL,settled TEXT,
            provider TEXT,model TEXT,duration REAL,finish TEXT,
            limit_source TEXT,
            reported INTEGER NOT NULL DEFAULT 0,
            cached INTEGER,
            reasoning INTEGER,
            cache_total INTEGER,
            cache_brief INTEGER,
            cache_extended INTEGER,
            previous TEXT,
            section TEXT,
            change_bytes INTEGER,
            report TEXT,
            proposal_tools TEXT,
            proposal_count INTEGER);
        CREATE TABLE IF NOT EXISTS budget_waits(
            run TEXT PRIMARY KEY REFERENCES runs(id),event TEXT NOT NULL,reset INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS budget_events ON budget_waits(event);
        CREATE TABLE IF NOT EXISTS operating_admissions(
            root TEXT PRIMARY KEY REFERENCES runs(id),stimulus TEXT NOT NULL,
            period INTEGER NOT NULL,completed INTEGER NOT NULL DEFAULT 0) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS admitted_stimulus ON operating_admissions(stimulus);
        CREATE VIEW IF NOT EXISTS active_admissions AS
            SELECT root,stimulus,period FROM operating_admissions WHERE completed=0;
        CREATE TABLE IF NOT EXISTS operating_periods(
            period INTEGER PRIMARY KEY,tokens INTEGER,gbp_nano INTEGER);
        CREATE TABLE IF NOT EXISTS operating_holds(
            root TEXT PRIMARY KEY REFERENCES runs(id),released TEXT) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS weekly_charges(
            attempt TEXT PRIMARY KEY REFERENCES attempts(id),period INTEGER NOT NULL,
            price TEXT,ri INTEGER NOT NULL,ro INTEGER NOT NULL,
            verified_input INTEGER,verified_output INTEGER) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS weekly_period ON weekly_charges(period);
        CREATE VIEW IF NOT EXISTS weekly_attempts AS
        SELECT a.*,CASE WHEN a.state='reserved'
            AND r.state IN ('completed','cancelled','interrupted','uncertain','failed')
            THEN 'uncertain' ELSE a.state END AS billing_state
        FROM attempts a JOIN runs r ON r.id=a.run;
        CREATE TABLE IF NOT EXISTS model_evidence(
            attempt TEXT NOT NULL REFERENCES attempts(id),direction TEXT NOT NULL,
            availability TEXT NOT NULL,parts TEXT,PRIMARY KEY(attempt,direction));
        CREATE INDEX IF NOT EXISTS run_attempts ON attempts(run);
        CREATE INDEX IF NOT EXISTS recent_attempts ON attempts(started);
        CREATE TABLE IF NOT EXISTS recall_receipts(
            id INTEGER PRIMARY KEY,root TEXT NOT NULL REFERENCES runs(id),
            run TEXT NOT NULL REFERENCES runs(id),visit TEXT NOT NULL,digest TEXT NOT NULL,
            sources TEXT NOT NULL,UNIQUE(run,visit,digest));
        CREATE INDEX IF NOT EXISTS recall_root ON recall_receipts(root,digest);
        CREATE TABLE IF NOT EXISTS recall_deliveries(
            attempt TEXT REFERENCES attempts(id),receipt INTEGER REFERENCES recall_receipts(id),
            PRIMARY KEY(attempt,receipt)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS delivered_receipts ON recall_deliveries(receipt);
        CREATE TABLE IF NOT EXISTS recall_ambiguities(
            attempt TEXT REFERENCES attempts(id),receipt INTEGER REFERENCES recall_receipts(id),
            PRIMARY KEY(receipt,attempt)) WITHOUT ROWID;
        """));

    private void InitializeCheckpointStore() =>
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS execution_checkpoints(
              run TEXT PRIMARY KEY REFERENCES runs(id) ON DELETE CASCADE,
              revision INTEGER NOT NULL,
              body TEXT NOT NULL CHECK(json_valid(body))
            );
            CREATE TABLE IF NOT EXISTS operation_receipts(
              run TEXT REFERENCES runs(id) ON DELETE CASCADE,
              visit TEXT NOT NULL,
              body TEXT NOT NULL CHECK(json_valid(body)),
              PRIMARY KEY(run,visit)
            )
            """);

    private void InitializeGrantStore() =>
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS bearer_grants(
              id TEXT PRIMARY KEY, parent TEXT REFERENCES bearer_grants(id), digest BLOB UNIQUE,
              expires INTEGER NOT NULL, issue INTEGER NOT NULL, scopes TEXT NOT NULL,
              version TEXT, remaining INTEGER NOT NULL, revoked INTEGER NOT NULL, depth INTEGER
            );
            CREATE INDEX IF NOT EXISTS grants_parent ON bearer_grants(parent);
            CREATE TABLE IF NOT EXISTS custom_brain_grants(
              approved TEXT PRIMARY KEY REFERENCES bearer_grants(id)
            );
            CREATE TABLE IF NOT EXISTS command_grants(
              grant_id TEXT PRIMARY KEY REFERENCES bearer_grants(id), workflow TEXT NOT NULL,
              environment TEXT NOT NULL, revision TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS command_target ON command_grants(workflow,environment);
            CREATE TABLE IF NOT EXISTS grant_runs(
              run TEXT PRIMARY KEY REFERENCES runs(id), grant_id TEXT REFERENCES bearer_grants(id)
            );
            CREATE TABLE IF NOT EXISTS grant_audit(
              created TEXT NOT NULL, caller TEXT, operation TEXT NOT NULL, target TEXT
            );
            """);
}
