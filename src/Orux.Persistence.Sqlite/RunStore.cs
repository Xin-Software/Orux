using Microsoft.Data.Sqlite;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
    : IDisposable,
        IRunAdmission,
        IBrainGuidance,
        ISessionStore,
        IExecutionRecords,
        IHumanInteractions,
        IRunDispatch,
        IDiscoveryDispatch,
        IBlockState,
        IResourceUse,
        IToolOperations
{
    private readonly SqliteConnection db;
    private readonly SqliteWriteContext writer;
    private readonly SessionCheckouts checkouts;
    private readonly bool captureEvidence;
    private readonly SqliteAccounting accounting;
    /// <summary>Gets the resource accounting service used by the store.</summary>
    public IResourceAccounting Accounting => accounting;
    /// <summary>Gets the workflow definition store.</summary>
    public IWorkflowDefinitions Definitions { get; }
    private readonly Lock wakeLock = new();
    private bool disposed;
    private readonly SemaphoreSlim wake = new(0, 8);
    private const int SupportedSchema = 8;
    private const string Columns =
        "id,workflow,version,state,created,result,session,CASE WHEN result IS NOT NULL THEN "
        + "(SELECT CASE WHEN json_valid(body) THEN json_type(body,'$.customProperties.oruxData') "
        + "END FROM workflow_revisions WHERE version=runs.version) END,(SELECT value FROM "
        + "block_values WHERE run=runs.id AND name='reply.outcome' AND runs.state='completed')";

    /// <summary>Gets the catalog of workflow resources.</summary>
    public Catalog Catalog { get; }
    private ActiveRunRegistry Active { get; }
    /// <summary>Gets the limits used to govern runs.</summary>
    public ExecutionLimits Limits { get; }

    /// <summary>Opens and initializes the SQLite run store.</summary>
    public RunStore(
        string path,
        ExecutionLimits? limits = null,
        int databaseMiB = 512,
        Catalog? catalog = null,
        ActiveRunRegistry? active = null,
        bool captureEvidence = true,
        TimeProvider? clock = null
    )
    {
        this.captureEvidence = captureEvidence;
        Active = active ?? new();
        Catalog = catalog ?? new();
        Limits = limits ?? new ExecutionLimits();
        Limits.Weekly?.Validate();
        db = new(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()
        );
        if (databaseMiB is < 1 or > 16384)
            throw new InvalidDataException(
            "Application database limit must be 1 to 16384 MiB"
        );
        db.Open();
        // A native cancellation turn must not decide uncertainty while a live
        // operation is still closing pipes and recording its settlement.
        db.CreateFunction<string, bool>("orux_active_operation", Active.HasOperation);
        writer = new(db);
        checkouts = new(writer);
        accounting = new(
            writer,
            Limits,
            InvocationPolicyCurrent,
            Catalog,
            captureEvidence,
            clock ?? TimeProvider.System
        );
        Definitions = new SqliteWorkflowDefinitions(writer, CheckPublication, CommitProcedure);
        ConfigureStorage(databaseMiB);
        int schema;
        try
        {
            schema = CheckSchema(db, Catalog.Access.Owner);
        }
        catch
        {
            db.Dispose();
            throw;
        }
        if (schema == 0)
            writer.Write(
            () => writer.Exec(
            """
            CREATE TABLE runs(id TEXT PRIMARY KEY, owner TEXT NOT NULL, key TEXT NOT NULL,
              workflow TEXT NOT NULL, version TEXT NOT NULL, prompt TEXT NOT NULL, state TEXT NOT
              NULL,
              created TEXT NOT NULL, result TEXT, session TEXT REFERENCES sessions(id),updated TEXT
              NOT NULL,checkpoint_at TEXT,record_revision INTEGER NOT NULL DEFAULT 0,
              UNIQUE(owner,key));
            CREATE INDEX ready ON runs(state,created);
            CREATE TABLE activity_charges(run TEXT PRIMARY KEY REFERENCES runs(id),activations
            INTEGER NOT NULL);
            CREATE TABLE mutation_receipts(run TEXT REFERENCES runs(id),visit TEXT,variable TEXT NOT
            NULL,value TEXT NOT NULL,PRIMARY KEY(run,visit));
            CREATE TABLE sessions(id TEXT PRIMARY KEY,owner TEXT NOT NULL,workflow TEXT NOT
                    NULL,revision INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE preferences(owner TEXT PRIMARY KEY,workflow TEXT);
                    PRAGMA user_version=8;
            """
        )
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS resolutions(run TEXT NOT NULL REFERENCES runs(id),type "
                + "TEXT NOT NULL,id TEXT NOT NULL,revision TEXT NOT NULL)"
        );
        writer.Exec("CREATE INDEX IF NOT EXISTS resolutions_run ON resolutions(run)");
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS inbox(event TEXT PRIMARY KEY,run TEXT UNIQUE REFERENCES "
                + "runs(id),value TEXT NOT NULL,digest TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS external(run TEXT PRIMARY KEY REFERENCES runs(id),key TEXT "
                + "UNIQUE NOT NULL,revision TEXT NOT NULL,remote TEXT,value TEXT,polls INTEGER NOT "
                + "NULL,due TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS callbacks(event TEXT PRIMARY KEY,run TEXT NOT NULL "
                + "REFERENCES runs(id),digest TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS local_intents(run TEXT PRIMARY KEY REFERENCES runs(id),"
                + "done INTEGER NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS admissions(run TEXT PRIMARY KEY REFERENCES runs(id),"
                + "fingerprint TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS external_failures(run TEXT PRIMARY KEY REFERENCES runs(id))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS annotations(run TEXT REFERENCES runs(id),seq INTEGER,actor "
                + "TEXT NOT NULL,note TEXT NOT NULL,PRIMARY KEY(run,seq))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS policies(run TEXT PRIMARY KEY REFERENCES runs(id), "
                + "revision TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS provider_snapshots("
                + "run TEXT PRIMARY KEY REFERENCES runs(id))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS snapshot_providers("
                + "run TEXT NOT NULL REFERENCES provider_snapshots(run),"
                + "provider TEXT NOT NULL,revision TEXT NOT NULL,PRIMARY KEY(run,provider))"
        );
        writer.Exec("CREATE TEMP TABLE dispatching(run TEXT PRIMARY KEY)");
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS reasons(run TEXT PRIMARY KEY REFERENCES runs(id),reason "
                + "TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS remote_checkpoints(run TEXT PRIMARY KEY REFERENCES "
                + "runs(id),checkpoint TEXT)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS local_calls(id TEXT PRIMARY KEY,run TEXT REFERENCES "
                + "runs(id),intent INTEGER NOT NULL,done INTEGER NOT NULL,visit TEXT,tool TEXT,"
                + "started TEXT NOT NULL,settled TEXT,status TEXT NOT NULL,result TEXT,"
                + "evidence_availability TEXT NOT NULL DEFAULT 'unavailable',model_attempt TEXT "
                + "REFERENCES attempts(id))"
        );
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('local_calls') WHERE name='visit'"
        ) == null)
            throw new InvalidDataException(
                "Obsolete development state. Reset the state directory for the operational value "
                    + "architecture."
            );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS metrics(run TEXT REFERENCES runs(id),name TEXT NOT NULL,"
                + "value REAL NOT NULL,seq INTEGER NOT NULL,PRIMARY KEY(run,seq))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS external_decisions(run TEXT REFERENCES runs(id),key TEXT "
                + "NOT NULL,checkpoint TEXT NOT NULL,digest TEXT NOT NULL,operation TEXT NOT NULL,"
                + "outcome TEXT NOT NULL,PRIMARY KEY(run,key),UNIQUE(run,checkpoint))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS remote_cancellations(run TEXT PRIMARY KEY REFERENCES "
                + "runs(id))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS session_providers(session TEXT REFERENCES sessions(id),"
                + "provider TEXT,revision TEXT NOT NULL,PRIMARY KEY(session,provider))"
        );
        writer.Exec("CREATE INDEX IF NOT EXISTS runs_session_owner ON runs(session,owner)");
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS session_labels(session TEXT PRIMARY KEY REFERENCES "
                + "sessions(id), title TEXT, archived INTEGER NOT NULL DEFAULT 0)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS resource_scopes(run TEXT REFERENCES runs(id),block TEXT,"
                + "grants TEXT NOT NULL,PRIMARY KEY(run,block))"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS session_workspaces(session TEXT PRIMARY KEY REFERENCES "
                + "sessions(id),workspace TEXT NOT NULL,revision TEXT NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS workspace_usage(workspace TEXT PRIMARY KEY,files INTEGER "
                + "NOT NULL,bytes INTEGER NOT NULL)"
        );
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS tool_artifacts(id TEXT PRIMARY KEY REFERENCES "
                + "local_calls(id),run TEXT REFERENCES runs(id),root TEXT NOT NULL,expires INTEGER "
                + "NOT NULL,body TEXT NOT NULL,size INTEGER NOT NULL)"
        );
        writer.Exec("CREATE INDEX IF NOT EXISTS tool_artifacts_run ON tool_artifacts(run)");
        writer.Exec(
            "CREATE TABLE IF NOT EXISTS tool_approvals(visit TEXT PRIMARY KEY REFERENCES "
                + "block_questions(id),digest TEXT NOT NULL,call TEXT UNIQUE REFERENCES "
                + "local_calls(id))"
        );
        InitializeInvocations();
        InitializeGrants();
        InitializeMemories();
        InitializeBrain();
        InitializeAttention();
        InitializeDialogueSearch();
        InitializeConversationBlocks();
        InitializeCheckpointRevision();
        InitializeLearning();
        InitializeDocuments();
        InitializeReferences();
        InitializeMemoryGraph();
        InitializeWorkflows();
        accounting.InitializeUsage();
        InitializeCheckouts();
        if (Catalog.PolicyRevision.Length != 0)
            writer.Write(UpgradeProviderSnapshots);
        if (Catalog.Access.RefreshEnvironments != null)
            writer.Write(RecoverEnvironments);
        Active.CancellationSettled += Wake;
        if (schema == 7)
            writer.Exec("PRAGMA user_version=8");
    }

    internal static int CheckSchema(SqliteConnection connection, string? owner)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        int schema = Convert.ToInt32(command.ExecuteScalar());
        if (schema > SupportedSchema)
            throw new InvalidDataException("Unsupported application database version");
        if (schema == 7)
        {
            command.CommandText = "SELECT 1 FROM sessions LIMIT 1";
            if (command.ExecuteScalar() != null)
                throw new InvalidDataException(
                    "Legacy workflow-pinned sessions. Drain and archive state before "
                        + "upgrading to independent sessions."
                );
        }
        if (schema is not (0 or 7 or SupportedSchema))
            throw new InvalidDataException(
                "Obsolete development database. Reset Orux state before "
                    + "starting the typed-only server."
            );
        if (schema != 0 && owner != null)
            CheckOwner(command, owner);
        return schema;
    }

    private static void CheckOwner(SqliteCommand command, string owner)
    {
        // Merging distinct owners can collide on idempotency keys and session defaults.
        command.CommandText = """
            SELECT 1 FROM runs WHERE owner<>$owner
            UNION ALL SELECT 1 FROM sessions WHERE owner<>$owner
            UNION ALL SELECT 1 FROM preferences WHERE owner<>$owner LIMIT 1
            """;
        command.Parameters.AddWithValue("$owner", owner);
        if (command.ExecuteScalar() != null)
        {
            throw new InvalidDataException(
                "Incompatible ledger ownership. Archive the original database pair "
                    + "and start with a fresh ORUX_STATE directory."
            );
        }
    }

    /// <summary>Releases the database connection and dispatch signal.</summary>
    public void Dispose()
    {
        Active.CancellationSettled -= Wake;
        db.Dispose();
        lock (wakeLock)
        {
            disposed = true;
            wake.Dispose();
        }
    }
    private void ConfigureStorage(int databaseMiB)
    {
        // Every SQLite index needs a root page. Leave room for data in a new minimum-size
        // ledger. Existing ledgers retain their page size and never require an implicit VACUUM.
        if (databaseMiB == 1 && writer.Scalar("PRAGMA page_count") is 0L)
            writer.Exec("PRAGMA page_size=1024");
        long pages = databaseMiB * 1048576L / Convert.ToInt64(writer.Scalar("PRAGMA page_size"));
        if (Convert.ToInt64(writer.Scalar($"PRAGMA max_page_count={pages}")) > pages)
            throw new InvalidDataException("Application database already exceeds configured limit");
        writer.Exec("PRAGMA journal_mode=WAL");
        writer.Exec("PRAGMA foreign_keys=ON");
    }
}
