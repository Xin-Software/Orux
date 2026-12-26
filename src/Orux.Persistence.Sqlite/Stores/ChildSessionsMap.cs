namespace Orux.Persistence.Sqlite;

internal sealed class SqliteChildSessionsMap(SqliteWriteContext db) : ChildSessionsMap
{

    internal override List<ChildSessionsRow> ChildSessions(string parent) =>
        db.Query<ChildSessionsRow>(
            """
            SELECT name,c.session,closed,environment FROM child_sessions c LEFT JOIN
                sessions e ON e.id=c.session AND e.environment IS NOT NULL
            WHERE parent=@parent ORDER BY name
            """,
            new { parent });

    internal override long? HasSession(string sessionId) =>
        db.Scalar<long?>(
            "SELECT 1 FROM child_sessions WHERE session=@sessionId", new { sessionId });

    internal override long? ReadChildSessions(string child, string parent) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM child_sessions WHERE parent=@child AND closed=0
            UNION ALL SELECT 1 FROM runs JOIN invocations ON child=id WHERE
                session=@child AND (consumed=0 OR (child=root AND state IN ('queued','running',
                'resuming','suspended','cancelling')))
            UNION ALL SELECT 1 FROM checkouts WHERE holder IS NOT NULL AND
                resource IN ('session/'||@child,'session/'||@parent)
            """,
            new { child, parent });

    internal override object? ReadChildSessionsSession(string parent, string close) =>
        db.Scalar(
            """
            SELECT session FROM child_sessions WHERE parent=@parent AND name=@close
            """,
            new { parent, close });

    internal override long? ReadDelegatedReadOnly(string id) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM child_sessions JOIN runs ON runs.session=child_sessions.session WHERE
                runs.id=@id AND readonly=1
            """,
            new { id });

    internal override long? ReadValidateChildAccess(
        string session,
        string? directory,
        bool readOnly) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM child_sessions WHERE session=@session AND directory IS @directory AND
                readonly=@readOnly
            """,
            new { session, directory, readOnly });

    internal override long? ReadValidateChildAccessSession(string session) =>
        db.Scalar<long?>(
            "SELECT 1 FROM child_sessions WHERE session=@session AND closed=1",
            new { session });

    internal override object? ReadWorkspaceDirectory(string id) =>
        db.Scalar(
            """
            SELECT directory FROM child_sessions JOIN runs ON
                runs.session=child_sessions.session WHERE runs.id=@id
            """,
            new { id });

    internal override int InsertDelegateSession(
        string parent,
        string name,
        string session,
        string? directory,
        bool readonlyArg) =>
        db.Execute(
            """
            INSERT INTO child_sessions(parent,name,session,directory,readonly) VALUES(@parent,
                @name,@session,@directory,@readonlyArg)
            """,
            new { parent, name, session, directory, readonlyArg });

    internal override int UpdateChildSessions(string child) =>
        db.Execute("UPDATE child_sessions SET closed=1 WHERE session=@child", new { child });
}
