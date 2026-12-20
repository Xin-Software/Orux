using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // The nearest explicit session owns resource selection. Invocation ancestry,
    // cancellation, scope and accounting always use the original execution tree.
    private string SessionRun(string run) =>
        writer.Scalar(
            """
            SELECT ancestor FROM run_tree JOIN runs ON id=ancestor
            LEFT JOIN invocations i ON i.child=ancestor
            WHERE run_tree.child=$0 AND session IS NOT NULL ORDER BY coalesce(i.depth,0) DESC
                LIMIT 1
            """,
            run
        ) as string
        ?? TraceParent(run).Root;

    /// <summary>Gets the directory that the parent delegated.</summary>
    public string? WorkspaceDirectory(string run)
    {
        lock (writer.Sync)
            return writer.Scalar(
                    "SELECT directory FROM child_sessions JOIN runs ON "
                        + "runs.session=child_sessions.session WHERE runs.id=$0",
                    SessionRun(run)
                ) as string;
    }

    private bool DelegatedReadOnly(string run) =>
        writer.Scalar(
            "SELECT 1 FROM child_sessions JOIN runs ON "
                + "runs.session=child_sessions.session WHERE runs.id=$0 AND readonly=1",
            SessionRun(run)
        ) != null;

    private void DelegateSession(
        string owner,
        string parent,
        string child,
        string root,
        ChildSession selection,
        string? profile = null
    )
    {
        string parentSession =
            writer.Scalar("SELECT session FROM runs WHERE id=$0", SessionRun(parent)) as string
            ?? throw new InvalidOperationException("parent_session_required");
        selection = ResolveSelection(parent, selection);
        string? directory = selection.Directory;
        string? environment = selection.InheritEnvironment
            ? SelectedEnvironment(parent).Environment : selection.Environment;
        bool readOnly = selection.ReadOnly;
        if (WorkspaceDirectory(parent) is { } inherited)
        {
            if (environment != SelectedEnvironment(parent).Environment)
                throw new InvalidOperationException("child_environment_mismatch");
            directory = directory == null ? inherited : inherited + "/" + directory;
        }
        if (environment != null)
        {
            DemandResource(parent, "environment", environment);
            DemandResource(child, "environment", environment);
        }
        string? session =
            writer.Scalar(
                "SELECT session FROM child_sessions WHERE parent=$0 AND name=$1",
                parentSession,
                selection.Name
            ) as string;
        if (session != null && profile != null)
            throw new InvalidOperationException("child_environment_mismatch");
        if (session == null)
        {
            session = NewSession(owner, "", null, null, environment).SessionId;
            writer.Exec(
                "INSERT INTO child_sessions(parent,name,session,directory,readonly) "
                    + "VALUES($0,$1,$2,$3,$4)",
                parentSession,
                selection.Name,
                session,
                directory,
                readOnly
            );
        }
        ValidateChildAccess(parent, child, session, directory, environment, readOnly);
        if (
            writer.Scalar(
                "SELECT 1 FROM invocations JOIN runs ON id=child WHERE session=$0 AND "
                    + "consumed=0 AND root=$1",
                session,
                root
            ) != null
        )
            throw new InvalidOperationException("child_session_busy");
        writer.Exec("UPDATE runs SET session=$1 WHERE id=$0", child, session);
        if (profile != null)
            PinProfile(session, profile);
        checkouts.Request(root, session);
        if (child == root)
            return;
        Acquire(root, dispatch: false);
        AcquireContext(child);
    }

    private List<string> OutstandingDelegates(string root) =>
        writer.Rows(
            """
            SELECT child FROM invocations JOIN runs ON id=child WHERE root=$0 AND consumed=0
                AND session IS NOT NULL AND state IN
                ('suspended','resuming','running','cancelling')
            """,
            r => r.GetString(0),
            root
        );

    /// <summary>Lists child sessions and optionally closes an idle child.</summary>
    public object ChildSessions(string owner, string parent, string? close) =>
        writer.Write(
            () =>
        {
            Session(owner, parent);
            if (close != null)
            {
                string child =
                    writer.Scalar(
                        "SELECT session FROM child_sessions WHERE parent=$0 AND name=$1",
                        parent,
                        close
                    ) as string
                    ?? throw new ApiError(404, "unknown_child_session");
                if (
                    writer.Scalar(
                        $$"""
                        SELECT 1 FROM child_sessions WHERE parent=$0 AND closed=0
                        UNION ALL SELECT 1 FROM runs JOIN invocations ON child=id WHERE
                            session=$0 AND (consumed=0 OR (child=root AND {{Unfinished}}))
                        UNION ALL SELECT 1 FROM checkouts WHERE holder IS NOT NULL AND
                            resource IN ('session/'||$0,'session/'||$1)
                        """,
                        child,
                        parent
                    ) != null
                )
                    throw new ApiError(409, "child_session_busy");
                writer.Exec("UPDATE child_sessions SET closed=1 WHERE session=$0", child);
            }
            return writer.Rows(
                """
                SELECT name,c.session,closed,environment FROM child_sessions c LEFT JOIN
                    session_environments e ON e.session=c.session
                WHERE parent=$0 ORDER BY name
                """,
                r => new
                {
                    name = r.GetString(0),
                    sessionId = r.GetString(1),
                    closed = r.GetBoolean(2),
                    environmentId = r.IsDBNull(3) ? null : r.GetString(3),
                },
                parent
            );
        }
        );

    private ChildSession ResolveSelection(string parent, ChildSession selection)
    {
        string Value(string key) =>
            ReadContext(ContextId(parent), "vars.session." + key)
            ?? throw new InvalidOperationException("missing_child_configuration");
        string Text(string key) =>
            System.Text.Json.JsonSerializer.Deserialize<string>(Value(key))
            ?? throw new InvalidOperationException("missing_child_configuration");
        if (selection.NameVariable != null)
            selection = selection with { Name = Text(selection.NameVariable) };
        if (!WorkflowDesign.Identifier(selection.Name))
            throw new InvalidOperationException("invalid_child_name");
        string? directory =
            selection.DirectoryVariable == null
                ? selection.Directory
                : Text(selection.DirectoryVariable);
        ValidateChildDirectory(directory);
        string? environment =
            selection.EnvironmentVariable == null
                ? selection.Environment
                : Text(selection.EnvironmentVariable);
        if (selection.Environments != null && !selection.Environments.Contains(environment))
            throw new InvalidOperationException("invalid_child_environment");
        bool readOnly =
            selection.ReadOnly
            || DelegatedReadOnly(parent)
            || selection.ReadOnlyVariable != null
                && System.Text.Json.JsonSerializer.Deserialize<bool>(
                    Value(selection.ReadOnlyVariable)
                );
        return selection with
        {
            Directory = directory,
            Environment = environment,
            ReadOnly = readOnly
        };
    }

    private void ValidateChildAccess(
        string parent,
        string child,
        string session,
        string? directory,
        string? environment,
        bool readOnly
    )
    {
        if (
            writer.Scalar("SELECT 1 FROM child_sessions WHERE session=$0 AND closed=1", session)
            != null
        )
            throw new InvalidOperationException("child_session_closed");
        if (
            writer.Scalar("SELECT environment FROM session_environments WHERE session=$0", session)
                as string
            != environment
        )
            throw new InvalidOperationException("child_environment_mismatch");
        if (
            writer.Scalar(
                "SELECT 1 FROM child_sessions WHERE session=$0 AND directory IS $1 AND readonly=$2",
                session,
                directory,
                readOnly
            ) == null
        )
            throw new InvalidOperationException("child_workspace_mismatch");
        if (environment != null)
        {
            Resource resource = Catalog.Resources.Single(
                r =>
                r.Type == "environment" && r.Id == environment
            );
            if (
                writer.Scalar("SELECT revision FROM session_environments WHERE session=$0", session)
                    as string
                != resource.Revision
            )
                throw new InvalidOperationException("child_environment_revision_changed");
            if (readOnly && resource.Capabilities is EnvironmentPolicy { Workspace: null })
                throw new InvalidOperationException("read_only_child_requires_workspace");
            if (
                directory != null
                && resource.Capabilities is not EnvironmentPolicy { Workspace: not null }
            )
                throw new InvalidOperationException("child_workspace_required");
            if (resource.Capabilities is EnvironmentPolicy { Workspace: { } workspace })
            {
                DemandResource(parent, "workspace", workspace);
                DemandResource(child, "workspace", workspace);
            }
        }
    }

    private static void ValidateChildDirectory(string? directory)
    {
        if (
            directory != null
            && (
                directory.Length > 256
                || directory
                    .Split('/')
                    .Any(part => !WorkflowDesign.Identifier(part) && part is not ".worktrees")
            )
        )
            throw new InvalidOperationException("invalid_child_directory");
    }
}
