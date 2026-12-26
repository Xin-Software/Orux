namespace Orux.Persistence.Sqlite;

internal sealed class SessionsMap(SqliteWriteContext db)
{
    internal sealed class SessionRow
    {
        internal string? Environment { get; init; }
        internal string? Title { get; init; }
        internal string? Workspace { get; init; }
        internal string? Version { get; init; }
        internal string Workflow { get; init; } = null!;
        internal string Id { get; init; } = null!;
        internal long Revision { get; init; }
        internal bool Archived { get; init; }
        internal string? LatestWorkflow { get; init; }
        internal string State { get; init; } = null!;
        internal string Created { get; init; } = null!;
    }

    internal long Count() =>
        db.Scalar<long>("SELECT count(*) FROM sessions");

    internal List<SessionRow> Session(string owner, string id) =>
        db.Query<SessionRow>(
            """
            SELECT s.id,s.workflow,s.revision,s.draft_version AS Version,s.title,
                coalesce(s.archived,0) AS Archived,s.workspace,s.environment FROM sessions s WHERE
                s.owner=@owner AND s.id=@id
            """,
            new { owner, id });

    internal List<SessionRow> List(string owner, bool archived) =>
        db.Query<SessionRow>(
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

    internal sealed record NewSession(
        string Id,
        string Owner,
        string Workflow,
        string? DraftVersion,
        string? Workspace,
        string? WorkspaceRevision,
        string? Environment,
        string? EnvironmentRevision);

    internal void Insert(NewSession session) =>
        db.Execute(
            """
            INSERT INTO sessions(id,owner,workflow,draft_version,workspace,workspace_revision,
                environment,environment_revision)
            VALUES(@Id,@Owner,@Workflow,@DraftVersion,@Workspace,@WorkspaceRevision,
                @Environment,@EnvironmentRevision)
            """,
            session);

    internal int UpdatePublishContext(string session) =>
        db.Execute("UPDATE sessions SET revision=revision+1 WHERE id=@session", new { session });

    internal void SetLabel(string id, string? title, bool archived) =>
        db.Execute(
            "UPDATE sessions SET title=@title,archived=@archived WHERE id=@id",
            new { id, title, archived });

    internal void PinEnvironment(string id, string environment, string revision) =>
        Pin(
            "UPDATE sessions SET environment=@environment,environment_revision=@revision " +
            "WHERE id=@id AND environment IS NULL",
            new { id, environment, revision });

    internal void MarkBrainSession(string id) =>
        Pin("UPDATE sessions SET is_brain=1 WHERE id=@id AND is_brain=0", new { id });

    private void Pin(string sql, object parameters)
    {
        if (db.Execute(sql, parameters) != 1)
            throw new InvalidDataException("Cannot pin a missing or previously pinned session.");
    }

    internal long? HasSession(string id) =>
        db.Scalar<long?>("SELECT 1 FROM sessions WHERE id=@id AND is_brain=1", new { id });

    internal long? ReadProtectedWorkflow(string id) =>
        db.Scalar<long?>(
            "SELECT 1 FROM sessions WHERE workflow=@id AND is_brain=1 LIMIT 1",
            new { id });

    internal string? GetEnvironmentBySession(string id) =>
        db.Scalar<string>("SELECT environment FROM sessions WHERE id=@id", new { id });

    internal string? GetRevisionBySession(string id) =>
        db.Scalar<string>("SELECT environment_revision FROM sessions WHERE id=@id", new { id });

    internal string? ReadObjectiveProgress(string run) =>
        db.Scalar<string>(
            "SELECT substr(environment,2) FROM sessions s " +
            "JOIN runs r ON s.id=r.session WHERE r.id=@run",
            new { run });

    internal string? ReadSessionProfile(string id) =>
        db.Scalar<string>("SELECT substr(environment,2) FROM sessions WHERE id=@id", new { id });

    internal List<string> Request(string session) =>
        db.Query<string>(
            """
            SELECT 'session/'||@session UNION ALL SELECT 'workspace/'||workspace FROM
                sessions WHERE id=@session AND workspace IS NOT NULL
            UNION ALL SELECT 'environment/'||environment FROM sessions
                WHERE id=@session AND environment IS NOT NULL
            """,
            new { session });
}
