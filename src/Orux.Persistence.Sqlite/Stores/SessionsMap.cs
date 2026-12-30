using Orux.Application.Resources;
namespace Orux.Persistence.Sqlite;

[LedgerTable("Sessions")]
internal sealed partial class SqliteSessionStore
{
    public long Count() =>
        db.Scalar<long>("SELECT count(*) FROM sessions");

    private List<SessionProjection> Details(string owner, string id) =>
        db.Query<SessionProjection>(
            """
            SELECT s.id,s.workflow,s.revision,s.draft_version AS Version,s.title,
                coalesce(s.archived,0) AS Archived,s.workspace,s.environment FROM sessions s WHERE
                s.owner=@owner AND s.id=@id
            """,
            new { owner, id });

    private List<SessionProjection> List(string owner, bool archived) =>
        db.Query<SessionProjection>(
            """
            SELECT s.id,s.workflow,s.revision,s.draft_version AS Version,s.title,
                coalesce(s.archived,0) AS Archived,s.workspace,s.environment, r.workflow AS
                    LatestWorkflow,r.state,r.created
            FROM sessions s

            LEFT JOIN runs r ON r.rowid=(
                SELECT rowid FROM runs WHERE session=s.id AND owner=s.owner
                ORDER BY rowid DESC LIMIT 1
            )
            WHERE s.owner=@owner AND s.id NOT IN (SELECT session FROM child_sessions)
                AND s.is_brain=0
                AND coalesce(s.archived,0)=@archived
            ORDER BY s.rowid DESC LIMIT 100
            """,
            new { owner, archived });

    public void Add(NewSession session) =>
        db.Execute(
            """
            INSERT INTO sessions(id,owner,workflow,draft_version,workspace,workspace_revision,
                environment,environment_revision)
            VALUES(@Id,@Owner,@Workflow,@DraftVersion,@Workspace,@WorkspaceRevision,
                @Environment,@EnvironmentRevision)
            """,
            session);

    public void AdvanceRevision(string session) =>
        db.Execute("UPDATE sessions SET revision=revision+1 WHERE id=@session", new { session });

    public Session? Load(string owner, string id) =>
        Details(owner, id).Select(r => new Session(owner, r.Id, r.Title, r.Archived))
            .SingleOrDefault();

    public void Save(Session session)
    {
        if (db.Execute(
            """
            UPDATE sessions SET title=@Title,archived=@Archived WHERE id=@Id AND owner=@Owner
            """,
            session) != 1)
            throw new InvalidOperationException("Session ownership changed.");
    }

    public RunSession? Get(Catalog catalog, string owner, string id) =>
        Details(owner, id).Select(r => Project(catalog, r)).SingleOrDefault();

    public List<RunSession> List(Catalog catalog, string owner, bool archived) =>
        List(owner, archived).ConvertAll(r => Project(catalog, r));

    private static RunSession Project(Catalog catalog, SessionProjection r)
    {
        string workflow = r.Workflow;
        bool draft = r.Version is not null;
        string? version = draft
            ? r.Version!
            : catalog.Active.GetValueOrDefault(workflow)
                ?? catalog.Builtins.GetValueOrDefault(workflow);
        return new(r.Id, workflow, r.Revision, version)
        {
            Draft = draft,
            LatestRun = r.LatestWorkflow is null
                ? null : new SessionRunSummary(r.LatestWorkflow, r.State, r.Created),
            EnvironmentId = r.Environment,
            Title = r.Title,
            Archived = r.Archived,
            Entry = catalog.Entry(version),
            WorkspaceId = r.Workspace,
            Workspace =
                workflow == "workspace-agent"
                || catalog
                    .DesignFor(version)
                    ?.Rows.Any(
                        row =>
                        row.Tools?.Any(t => t is "list_files" or "read_file" or "write_file")
                        == true) == true,
        };
    }

    public void PinEnvironment(string id, string environment, string revision) =>
        Pin(
            "UPDATE sessions SET environment=@environment,environment_revision=@revision " +
            "WHERE id=@id AND environment IS NULL",
            new { id, environment, revision });

    public void MarkBrainSession(string id) =>
        Pin("UPDATE sessions SET is_brain=1 WHERE id=@id AND is_brain=0", new { id });

    private void Pin(string sql, object parameters)
    {
        if (db.Execute(sql, parameters) != 1)
            throw new InvalidDataException("Cannot pin a missing or previously pinned session.");
    }

    public bool HasSession(string id) =>
        db.Scalar<long?>("SELECT 1 FROM sessions WHERE id=@id AND is_brain=1", new { id }) != null;

    public bool IsWorkflowProtected(string id) =>
        db.Scalar<long?>(
            "SELECT 1 FROM sessions WHERE workflow=@id AND is_brain=1 LIMIT 1",
            new { id }) != null;

    public string? GetEnvironmentBySession(string id) =>
        db.Scalar<string>("SELECT environment FROM sessions WHERE id=@id", new { id });

    public string? GetRevisionBySession(string id) =>
        db.Scalar<string>("SELECT environment_revision FROM sessions WHERE id=@id", new { id });

    public string? ReadObjectiveProgress(string run) =>
        db.Scalar<string>(
            "SELECT substr(environment,2) FROM sessions s " +
            "JOIN runs r ON s.id=r.session WHERE r.id=@run",
            new { run });

    public string? ReadSessionProfile(string id) =>
        db.Scalar<string>("SELECT substr(environment,2) FROM sessions WHERE id=@id", new { id });

    private List<string> Request(string session) =>
        db.Query<string>(
            """
            SELECT 'session/'||@session UNION ALL SELECT 'workspace/'||workspace FROM
                sessions WHERE id=@session AND workspace IS NOT NULL
            UNION ALL SELECT 'environment/'||environment FROM sessions
                WHERE id=@session AND environment IS NOT NULL
            """,
            new { session });

    /// <summary>Projects session data from sessions.</summary>
    private sealed class SessionProjection
    {
        /// <summary>Gets the environment.</summary>
        public string? Environment { get; init; }
        /// <summary>Gets the title.</summary>
        public string? Title { get; init; }
        /// <summary>Gets the workspace.</summary>
        public string? Workspace { get; init; }
        /// <summary>Gets the version.</summary>
        public string? Version { get; init; }
        /// <summary>Gets the workflow.</summary>
        public string Workflow { get; init; } = null!;
        /// <summary>Gets the record identifier.</summary>
        public string Id { get; init; } = null!;
        /// <summary>Gets the revision.</summary>
        public long Revision { get; init; }
        /// <summary>Indicates whether archived applies.</summary>
        public bool Archived { get; init; }
        /// <summary>Gets the latest workflow.</summary>
        public string? LatestWorkflow { get; init; }
        /// <summary>Gets the state.</summary>
        public string State { get; init; } = null!;
        /// <summary>Gets the created.</summary>
        public string Created { get; init; } = null!;
    }
}
