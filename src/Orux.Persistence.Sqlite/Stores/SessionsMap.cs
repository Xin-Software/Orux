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
            SELECT s.id,s.workflow,s.revision,v.version,l.title, coalesce(l.archived,0) AS
                Archived , w.workspace, (SELECT environment FROM session_environments WHERE
                session=s.id) AS Environment FROM sessions s
            LEFT JOIN session_workspaces w ON w.session=s.id LEFT JOIN draft_sessions v ON
                v.session=s.id LEFT JOIN session_labels l ON l.session=s.id WHERE
                s.owner=@owner AND s.id=@id
            """,
            new { owner, id });

    internal List<SessionRow> List(string owner, bool archived) =>
        db.Query<SessionRow>(
            """
            SELECT s.id,s.workflow,s.revision,v.version,l.title, coalesce(l.archived,0) AS
                Archived , w.workspace, (SELECT environment FROM session_environments WHERE
                session=s.id) AS Environment, r.workflow AS LatestWorkflow,r.state,r.created
            FROM sessions s
            LEFT JOIN session_workspaces w ON w.session=s.id LEFT JOIN draft_sessions v ON
                v.session=s.id LEFT JOIN session_labels l ON l.session=s.id
            LEFT JOIN runs r ON r.rowid=(
                SELECT rowid FROM runs WHERE session=s.id AND owner=s.owner
                ORDER BY rowid DESC LIMIT 1
            )
            WHERE s.owner=@owner AND s.id NOT IN (SELECT session FROM child_sessions)
                AND s.id NOT IN (SELECT session FROM brain_sessions)
                AND coalesce(l.archived,0)=@archived
            ORDER BY s.rowid DESC LIMIT 100
            """,
            new { owner, archived });

    internal int Insert(string id, string owner, string workflow) =>
        db.Execute(
            """
            INSERT INTO sessions(id,owner,workflow) VALUES(@id,@owner,@workflow)
            """,
            new { id, owner, workflow });

    internal int UpdatePublishContext(string session) =>
        db.Execute("UPDATE sessions SET revision=revision+1 WHERE id=@session", new { session });
}
