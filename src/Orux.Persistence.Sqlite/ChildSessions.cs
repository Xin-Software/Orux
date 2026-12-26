using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SessionCommands
{
    // The nearest explicit session owns resource selection. Invocation ancestry,
    // cancellation, scope and accounting always use the original execution tree.
    internal string SessionRun(string run) =>
        writer.Execution.Invocations.ReadSessionRun(run) as string
        ?? Calls.TraceParent(run).Root;

    /// <summary>Gets the directory that the parent delegated.</summary>
    public string? WorkspaceDirectory(string run)
    {
        lock (writer.Sync)
            return writer.Session.ChildSessions.ReadWorkspaceDirectory(SessionRun(run)) as string;
    }

    internal bool DelegatedReadOnly(string run) =>
        writer.Session.ChildSessions.ReadDelegatedReadOnly(SessionRun(run)) != null;

    internal void DelegateSession(
        string owner,
        string parent,
        string child,
        string root,
        ChildSession selection,
        string? profile = null)
    {
        string parentSession =
            writer.Execution.Runs.GetSessionById(SessionRun(parent)) as string
            ?? throw new InvalidOperationException("parent_session_required");
        selection = ResolveSelection(parent, selection);
        string? directory = selection.Directory;
        string? environment = selection.InheritEnvironment
            ? Tools.SelectedEnvironment(parent).Environment : selection.Environment;
        bool readOnly = selection.ReadOnly;
        if (WorkspaceDirectory(parent) is { } inherited)
        {
            if (environment != Tools.SelectedEnvironment(parent).Environment)
                throw new InvalidOperationException("child_environment_mismatch");
            directory = directory == null ? inherited : inherited + "/" + directory;
        }
        if (environment != null)
        {
            Tools.DemandResource(parent, "environment", environment);
            Tools.DemandResource(child, "environment", environment);
        }
        string? session =
            writer.Session.ChildSessions
                .ReadChildSessionsSession(parentSession, selection.Name) as string;
        if (session != null && profile != null)
            throw new InvalidOperationException("child_environment_mismatch");
        if (session == null)
        {
            session = NewSession(owner, "", null, null, environment).SessionId;
            writer.Session.ChildSessions.InsertDelegateSession(
                parentSession,
                selection.Name,
                session,
                directory,
                readOnly);
        }
        ValidateChildAccess(parent, child, session, directory, environment, readOnly);
        if (
            writer.Execution.Invocations.ReadDelegateSession(session, root) != null
        )
            throw new InvalidOperationException("child_session_busy");
        writer.Execution.Runs.UpdateAssignChildContext(child, session);
        if (profile != null)
            Profiles.PinProfile(session, profile);
        checkouts.Request(root, session);
        if (child == root)
            return;
        Tools.Acquire(root, dispatch: false);
        AcquireContext(child);
    }

    internal List<string> OutstandingDelegates(string root) =>
        writer.Execution.Invocations.OutstandingDelegates(root);

    /// <summary>Lists child sessions and optionally closes an idle child.</summary>
    public object ChildSessions(string owner, string parent, string? close) =>
        writer.Write(
            () =>
        {
            Session(owner, parent);
            if (close != null)
            {
                string child =
                    writer.Session.ChildSessions.ReadChildSessionsSession(parent, close) as string
                    ?? throw new ApiError(404, "unknown_child_session");
                if (
                    writer.Session.ChildSessions.ReadChildSessions(child, parent) != null
                )
                    throw new ApiError(409, "child_session_busy");
                writer.Session.ChildSessions.UpdateChildSessions(child);
            }
            return writer.Session.ChildSessions.ChildSessions(parent).Select(r => new
            {
                name = r.Name,
                sessionId = r.Session,
                closed = r.Closed,
                environmentId = r.Environment,
            }).ToList();
        });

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
                    Value(selection.ReadOnlyVariable));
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
        bool readOnly)
    {
        if (
            writer.Session.ChildSessions.ReadValidateChildAccessSession(session)
            != null
        )
            throw new InvalidOperationException("child_session_closed");
        if (
            writer.Session.Sessions.GetEnvironmentBySession(session)
                as string
            != environment
        )
            throw new InvalidOperationException("child_environment_mismatch");
        if (
            writer.Session.ChildSessions.ReadValidateChildAccess(session, directory, readOnly) ==
                null
        )
            throw new InvalidOperationException("child_workspace_mismatch");
        if (environment != null)
        {
            Resource resource = Catalog.Resources.Single(
                r =>
                r.Type == "environment" && r.Id == environment);
            if (
                writer.Session.Sessions.GetRevisionBySession(session)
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
                Tools.DemandResource(parent, "workspace", workspace);
                Tools.DemandResource(child, "workspace", workspace);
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
