using Dapper;
using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

/// <summary>Owns one SQLite connection and composes the handlers that share its transactions.</summary>
public sealed partial class SqliteDatabase : IDisposable
{
    private readonly SqliteConnection db;
    private readonly RunServices services;
    private readonly SqliteWriteContext writer;
    private readonly SessionCheckouts checkouts;
    internal SqliteConversation Conversation { get; }
    private readonly bool captureEvidence;
    private readonly SqliteAccounting accounting;
    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => accounting;
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions { get; }
    /// <summary>Gets the checkpoint contract for workflow extensions.</summary>
    public ICheckpoints Checkpoints => Blocks;
    internal const int SupportedSchema = 13;

    /// <summary>Gets the catalog of workflow resources.</summary>
    public Catalog Catalog { get; }
    private ActiveRunRegistry Active { get; }
    /// <summary>Gets the limits used to govern runs.</summary>
    public ExecutionLimits Limits { get; }

    /// <summary>Opens and initializes the SQLite run store.</summary>
    public SqliteDatabase(
        string path,
        ExecutionLimits? limits = null,
        int databaseMiB = 512,
        Catalog? catalog = null,
        ActiveRunRegistry? active = null,
        bool captureEvidence = true,
        TimeProvider? clock = null)
    {
        this.captureEvidence = captureEvidence;
        Active = active ?? new();
        Catalog = catalog ?? new();
        Limits = limits ?? new ExecutionLimits();
        Limits.Weekly?.Validate();
        db = new(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        if (databaseMiB is < 1 or > 16384)
            throw new InvalidDataException(
                "Application database limit must be 1 to 16384 MiB");
        db.Open();
        // A native cancellation turn must not decide uncertainty while a live
        // operation is still closing pipes and recording its settlement.
        db.CreateFunction<string, bool>("orux_active_operation", Active.HasOperation);
        writer = new(db, Catalog);
        checkouts = new(writer);
        accounting = new(
            writer,
            Limits,
            run => ResolveCalls().InvocationPolicyCurrent(run),
            Catalog,
            captureEvidence,
            clock ?? TimeProvider.System);
        Definitions = new SqliteWorkflowDefinitions(
            writer,
            (publication, file) => ResolveLearning().CheckPublication(publication, file),
            file => ResolveLearning().CommitProcedure(file));
        Conversation = new(writer, Catalog);
        // Cross-domain calls start after composition. Never open a second connection.
        Budget = new(
            writer,
            Catalog,
            Limits,
            accounting);
        Access = new(
            writer,
            ResolveBrain,
            Catalog,
            ResolveTools);
        Documents = new(
            writer,
            Access,
            ResolveBrain,
            Catalog);
        Sessions = new(
            writer,
            Active,
            ResolveBlocks,
            ResolveBrain,
            ResolveCalls,
            Catalog,
            ResolveRuns,
            ResolveTools,
            checkouts);
        Tools = new(
            writer,
            Access,
            ResolveBrain,
            Budget,
            ResolveCalls,
            Catalog,
            Documents,
            ResolveLearning,
            Limits,
            ResolveRuns,
            Sessions,
            captureEvidence,
            checkouts,
            ResolveServices);
        Blocks = new(
            writer,
            Active,
            ResolveCalls,
            Catalog,
            ResolveRecords,
            ResolveRuns,
            Sessions,
            Tools,
            captureEvidence);
        Records = new(
            writer,
            Blocks,
            ResolveCalls,
            Catalog,
            Limits,
            ResolveRuns,
            accounting);
        Events = new(
            writer,
            ResolveRuns);
        Calls = new(
            writer,
            Access,
            ResolveAttention,
            Blocks,
            ResolveBrain,
            Budget,
            Catalog,
            ResolveLearning,
            Limits,
            ResolveRuns,
            Sessions,
            Tools,
            accounting,
            checkouts,
            ResolveServices);
        Runs = new(
            writer,
            Access,
            Active,
            Blocks,
            ResolveBrain,
            Budget,
            Calls,
            Catalog,
            ResolveDiscovery,
            ResolveEffort,
            Events,
            Limits,
            Records,
            Sessions,
            Tools,
            accounting,
            checkouts,
            ResolveServices);
        Effort = new(
            writer,
            ResolveBrain,
            Calls,
            Catalog,
            ResolveDiscovery,
            Documents,
            ResolveLearning,
            Limits,
            ResolveMemory,
            accounting);
        Memory = new(
            writer,
            Access,
            ResolveBrain,
            Catalog,
            ResolveDiscovery,
            Documents,
            Effort,
            ResolveLearning);
        Attention = new(
            writer,
            ResolveBrain,
            Catalog,
            Conversation,
            ResolveDiscovery,
            ResolveLearning,
            Limits,
            Memory);
        Discovery = new(
            writer,
            Attention,
            ResolveBrain,
            Budget,
            Catalog,
            Conversation,
            Documents,
            Effort,
            ResolveLearning,
            Memory,
            Runs,
            Sessions,
            accounting);
        Learning = new(
            writer,
            Access,
            Attention,
            ResolveBrain,
            Calls,
            Catalog,
            Definitions,
            Discovery,
            Documents,
            Effort,
            Memory,
            Records,
            Runs,
            captureEvidence,
            ResolveServices);
        Brain = new(
            writer,
            Access,
            Attention,
            Budget,
            Calls,
            Catalog,
            Conversation,
            Definitions,
            Discovery,
            Documents,
            Effort,
            Learning,
            Limits,
            Memory,
            Records,
            Runs,
            Sessions,
            Tools,
            accounting,
            ResolveServices);
        services = new(this);
        ConfigureStorage(databaseMiB);
        int schema;
        try
        {
            schema = CheckSchema(db, Catalog.Access.Owner);
            if (schema is 11 or 12)
                UpgradeAggregates(schema);
        }
        catch
        {
            db.Dispose();
            throw;
        }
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
        Calls.InitializeInvocations();
        writer.Grant.Initialize();
        writer.Memory.Initialize();
        Brain.InitializeBrain();
        Attention.InitializeAttention();
        Attention.InitializeDialogueSearch();
        Conversation.Initialize();
        Learning.InitializeLearning();
        writer.Document.Initialize();
        Learning.InitializeReferences();
        Memory.InitializeMemoryGraph();
        Blocks.InitializeWorkflows();
        if (schema is 0 or SupportedSchema)
            Records.InitializeEvidencePayloads(schema);
        accounting.InitializeUsage();
        Tools.InitializeCheckouts();
        writer.Checkpoint.Initialize();
        if (Catalog.Access.RefreshEnvironments != null)
            writer.Write(Access.RecoverEnvironments);
        Active.CancellationSettled += Runs.Wake;
    }

    internal static bool IntegrityCheck(SqliteConnection connection) =>
        connection.ExecuteScalar<string>("PRAGMA quick_check") == "ok";

    internal static int CheckSchema(SqliteConnection connection, string? owner)
    {
        int schema = connection.ExecuteScalar<int>("PRAGMA user_version");
        if (schema > SupportedSchema)
            throw new InvalidDataException("Unsupported application database version");
        if (schema is not (0 or 11 or 12 or SupportedSchema))
            throw new InvalidDataException(
                "Obsolete database. Reset Orux state by selecting a fresh ORUX_STATE directory.");
        if (schema != 0 && owner != null)
            CheckOwner(connection, owner);
        return schema;
    }

    private static void CheckOwner(SqliteConnection connection, string owner)
    {
        // Merging distinct owners can collide on idempotency keys and session defaults.
        const string sql = """
            SELECT 1 FROM runs WHERE owner<>@owner
            UNION ALL SELECT 1 FROM sessions WHERE owner<>@owner
            UNION ALL SELECT 1 FROM preferences WHERE owner<>@owner LIMIT 1
            """;
        if (connection.ExecuteScalar(sql, new { owner }) != null)
        {
            throw new InvalidDataException(
                "Incompatible ledger ownership. Archive the original database pair "
                    + "and start with a fresh ORUX_STATE directory.");
        }
    }

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        Active.CancellationSettled -= Runs.Wake;
        db.Dispose();
        Runs.Stop();
    }
    private void ConfigureStorage(int databaseMiB)
    {
        // Every SQLite index needs a root page. Leave room for data in a new minimum-size
        // ledger. Existing ledgers retain their page size and never require an implicit VACUUM.
        if (databaseMiB == 1 && writer.Scalar("PRAGMA page_count") is 0L)
            writer.Execute("PRAGMA page_size=1024");
        long pages = databaseMiB * 1048576L / Convert.ToInt64(writer.Scalar("PRAGMA page_size"));
        if (Convert.ToInt64(writer.Scalar($"PRAGMA max_page_count={pages}")) > pages)
            throw new InvalidDataException("Application database already exceeds configured limit");
        writer.Execute("PRAGMA journal_mode=WAL");
        writer.Execute("PRAGMA foreign_keys=ON");
    }
}
