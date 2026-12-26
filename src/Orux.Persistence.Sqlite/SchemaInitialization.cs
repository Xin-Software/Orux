namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization(
    SqliteWriteContext writer,
    Func<bool> indexLinks,
    Action<string> release,
    Func<int>? recover)
{
    internal const int SupportedSchema = 13;

    internal void Initialize(int schema)
    {
        if (schema == 0)
            writer.Write(
                () => writer.Execute(
            $"""
            CREATE TABLE runs(id TEXT PRIMARY KEY, owner TEXT NOT NULL, key TEXT NOT NULL,
              fingerprint TEXT NOT NULL, workflow TEXT NOT NULL, version TEXT NOT NULL,
              prompt TEXT NOT NULL, state TEXT NOT NULL,
              created TEXT NOT NULL, result TEXT, session TEXT REFERENCES sessions(id),updated TEXT
              NOT NULL,checkpoint_at TEXT,record_revision INTEGER NOT NULL DEFAULT 0,
            policy_revision TEXT,
            run_reason TEXT,
            activation_count INTEGER,
            quiet INTEGER NOT NULL DEFAULT 0,
            external_failed INTEGER NOT NULL DEFAULT 0,
            remote_cancelled INTEGER NOT NULL DEFAULT 0,
            remote_checkpoint TEXT,
            call_limit INTEGER,
            tool_limit INTEGER,
            activity_limit INTEGER,
            UNIQUE(owner,key));
            CREATE INDEX ready ON runs(state,created);
            CREATE TABLE mutation_receipts(run TEXT REFERENCES runs(id),visit TEXT,variable TEXT NOT
            NULL,value TEXT NOT NULL,PRIMARY KEY(run,visit));
            CREATE TABLE sessions(id TEXT PRIMARY KEY,owner TEXT NOT NULL,workflow TEXT NOT
                    NULL,revision INTEGER NOT NULL DEFAULT 0,
            title TEXT,
            archived INTEGER,
            workspace TEXT,
            workspace_revision TEXT,
            environment TEXT,
            environment_revision TEXT,
            draft_version TEXT,
            is_brain INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE preferences(owner TEXT PRIMARY KEY,workflow TEXT);
            PRAGMA user_version={SupportedSchema};
            """));
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS resolutions(run TEXT NOT NULL REFERENCES runs(id),type "
                + "TEXT NOT NULL,id TEXT NOT NULL,revision TEXT NOT NULL)");
        writer.Execute("CREATE INDEX IF NOT EXISTS resolutions_run ON resolutions(run)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS inbox(event TEXT PRIMARY KEY,run TEXT UNIQUE REFERENCES "
                + "runs(id),value TEXT NOT NULL,digest TEXT NOT NULL)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS external(run TEXT PRIMARY KEY REFERENCES runs(id),key TEXT "
                + "UNIQUE NOT NULL,revision TEXT NOT NULL,remote TEXT,value TEXT,polls INTEGER NOT "
                + "NULL,due TEXT NOT NULL)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS callbacks(event TEXT PRIMARY KEY,run TEXT NOT NULL "
                + "REFERENCES runs(id),digest TEXT NOT NULL)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS local_intents(run TEXT PRIMARY KEY REFERENCES runs(id),"
                + "done INTEGER NOT NULL)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS annotations(run TEXT REFERENCES runs(id),seq INTEGER,actor "
                + "TEXT NOT NULL,note TEXT NOT NULL,PRIMARY KEY(run,seq))");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS provider_snapshots("
                + "run TEXT PRIMARY KEY REFERENCES runs(id))");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS snapshot_providers("
                + "run TEXT NOT NULL REFERENCES provider_snapshots(run),"
                + "provider TEXT NOT NULL,revision TEXT NOT NULL,PRIMARY KEY(run,provider))");
        writer.Execute("CREATE TEMP TABLE dispatching(run TEXT PRIMARY KEY)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS local_calls(id TEXT PRIMARY KEY,run TEXT REFERENCES "
                + "runs(id),intent INTEGER NOT NULL,done INTEGER NOT NULL,visit TEXT,tool TEXT,"
                + "started TEXT NOT NULL,settled TEXT,status TEXT NOT NULL,result TEXT,"
                + "evidence_availability TEXT NOT NULL DEFAULT 'unavailable',model_attempt TEXT "
                + "REFERENCES attempts(id),command_digest TEXT)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS metrics(run TEXT REFERENCES runs(id),name TEXT NOT NULL,"
                + "value REAL NOT NULL,seq INTEGER NOT NULL,PRIMARY KEY(run,seq))");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS external_decisions(run TEXT REFERENCES runs(id),key TEXT "
                + "NOT NULL,checkpoint TEXT NOT NULL,digest TEXT NOT NULL,operation TEXT NOT NULL,"
                + "outcome TEXT NOT NULL,PRIMARY KEY(run,key),UNIQUE(run,checkpoint))");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS session_providers(session TEXT REFERENCES sessions(id),"
                + "provider TEXT,revision TEXT NOT NULL,PRIMARY KEY(session,provider))");
        writer.Execute("CREATE INDEX IF NOT EXISTS runs_session_owner ON runs(session,owner)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS resource_scopes(run TEXT REFERENCES runs(id),block TEXT,"
                + "grants TEXT NOT NULL,PRIMARY KEY(run,block))");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS workspace_usage(workspace TEXT PRIMARY KEY,files INTEGER "
                + "NOT NULL,bytes INTEGER NOT NULL)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS tool_artifacts(id TEXT PRIMARY KEY REFERENCES "
                + "local_calls(id),run TEXT REFERENCES runs(id),root TEXT NOT NULL,expires INTEGER "
                + "NOT NULL,body TEXT NOT NULL,size INTEGER NOT NULL)");
        writer.Execute("CREATE INDEX IF NOT EXISTS tool_artifacts_run ON tool_artifacts(run)");
        writer.Execute(
            "CREATE TABLE IF NOT EXISTS tool_approvals(visit TEXT PRIMARY KEY REFERENCES "
                + "block_questions(id),digest TEXT NOT NULL,call TEXT UNIQUE REFERENCES "
                + "local_calls(id))");
        InitializeInvocations();
        InitializeGrantStore();
        InitializeMemoryStore();
        InitializeBrain();
        InitializeAttention();
        InitializeDialogueSearch();
        InitializeConversation();
        InitializeLearning();
        InitializeDocumentStore();
        InitializeReferences();
        InitializeMemoryGraph();
        InitializeWorkflows();
        InitializeUsage();
        InitializeCheckouts();
        InitializeCheckpointStore();
        if (recover != null)
        {
            writer.Execute(
                "CREATE TABLE IF NOT EXISTS execution_catalog("
                    + "id INTEGER PRIMARY KEY CHECK(id=1), resources TEXT NOT NULL)");
            writer.Write(recover);
        }
    }
}
