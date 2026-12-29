using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions
{
    // The nearest explicit session owns resource selection. Invocation ancestry,
    // cancellation, scope and accounting always use the original execution tree.
    internal string SessionRun(string run) =>
        writer.Execution.ReadSessionRun(run)
        ?? writer.Execution.TraceParent(run).SingleOrDefault()?.Root ?? run;

    /// <summary>Gets the directory that the parent delegated.</summary>
    public string? WorkspaceDirectory(string run) =>
        writer.Queries.Get<WorkspaceDirectoryQuery, string?>(
            new WorkspaceDirectoryQuery(run)).Require();

    internal bool DelegatedReadOnly(string run) =>
        writer.Session.IsReadOnly(SessionRun(run));

    internal void DelegateSession(
        string owner,
        string parent,
        string child,
        string root,
        ChildSession selection,
        string? profile = null)
    {
        string parentSession =
            writer.Execution.GetSessionById(SessionRun(parent))
            ?? throw new InvalidOperationException("parent_session_required");
        selection = ResolveSelection(parent, selection);
        string? directory = selection.Directory;
        string? inherited = WorkspaceDirectory(parent);
        // Child admission already owns the transaction for this resolution.
        string? selected = selection.InheritEnvironment || inherited != null
            ? Tools.ResolveEnvironment(parent, record: true).Environment : null;
        string? environment = selection.InheritEnvironment ? selected : selection.Environment;
        bool readOnly = selection.ReadOnly;
        if (inherited != null)
        {
            if (environment != selected)
                throw new InvalidOperationException("child_environment_mismatch");
            directory = directory == null ? inherited : inherited + "/" + directory;
        }
        if (environment != null)
        {
            Tools.DemandResource(parent, "environment", environment);
            Tools.DemandResource(child, "environment", environment);
        }
        string? session =
            writer.Session.ReadChildSessionsSession(parentSession, selection.Name);
        if (session != null && profile != null)
            throw new InvalidOperationException("child_environment_mismatch");
        if (session == null)
        {
            session = NewSession(owner, "", null, null, environment).SessionId;
            writer.Session.Delegate(
                parentSession,
                selection.Name,
                session,
                directory,
                readOnly);
        }
        ValidateChildAccess(parent, child, session, directory, environment, readOnly);
        if (
            writer.Execution.HasOutstandingDelegate(session, root)
        )
            throw new InvalidOperationException("child_session_busy");
        writer.Execution.AssignSession(child, session);
        if (profile != null)
            Profiles.PinProfile(session, profile);
        checkouts.RequestCheckout(root, session);
        if (child == root)
            return;
        Tools.Acquire(root, dispatch: false);
        AcquireContext(child);
    }

    internal List<string> OutstandingDelegates(string root) =>
        writer.Execution.OutstandingDelegates(root);

    /// <summary>Lists child sessions and optionally closes an idle child.</summary>
    public object ChildSessions(string owner, string parent, string? close) =>
        writer.Commands.Send<ChildSessionsCommand, object>(
            new ChildSessionsCommand(owner, parent, close)).Require();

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
            writer.Session.IsClosedChild(session)
        )
            throw new InvalidOperationException("child_session_closed");
        if (
            writer.Session.GetEnvironmentBySession(session)
            != environment
        )
            throw new InvalidOperationException("child_environment_mismatch");
        if (
            !writer.Session.MatchesWorkspace(session, directory, readOnly)
        )
            throw new InvalidOperationException("child_workspace_mismatch");
        if (environment != null)
        {
            Resource resource = Catalog.Resources.Single(
                r =>
                r.Type == "environment" && r.Id == environment);
            if (
                writer.Session.GetRevisionBySession(session)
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

    string ISessionsProjection.SessionRun(string run) =>
        SessionRun(run);

    bool ISessionsProjection.DelegatedReadOnly(string run) =>
        DelegatedReadOnly(run);
}
