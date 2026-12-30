using Orux.Core;
using static Orux.Application.Ledger.LedgerSessions;

namespace Orux.Application.Ledger;

internal sealed class SessionDelegation(
    IExecutionStore executionData,
    BrainProfiles Profiles,
    Catalog Catalog,
    ISessionStateStore checkouts,
    SessionCheckouts sessionCheckouts,
    EnvironmentSelection environmentSelection,
    ResourceAccess resourceAccess,
    LedgerSessions ledgerSessions)
{
    internal void DelegateSession(
        string owner,
        string parent,
        string child,
        string root,
        ChildSession selection,
        string? profile = null)
    {
        string parentSession =
            executionData.GetSessionById(ledgerSessions.SessionRun(parent))
            ?? throw new InvalidOperationException("parent_session_required");
        selection = ResolveSelection(parent, selection);
        string? directory = selection.Directory;
        string? inherited = ledgerSessions.WorkspaceDirectory(parent);
        // Child admission already owns the transaction for this resolution.
        string? selected = selection.InheritEnvironment || inherited != null
            ? environmentSelection.ResolveEnvironment(parent, record: true).Environment : null;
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
            resourceAccess.DemandResource(parent, "environment", environment);
            resourceAccess.DemandResource(child, "environment", environment);
        }
        string? session =
            checkouts.ReadChildSessionsSession(parentSession, selection.Name);
        if (session != null && profile != null)
            throw new InvalidOperationException("child_environment_mismatch");
        if (session == null)
        {
            session = ledgerSessions.NewSession(owner, "", null, null, environment).SessionId;
            checkouts.Delegate(
                parentSession,
                selection.Name,
                session,
                directory,
                readOnly);
        }
        ValidateChildAccess(parent, child, session, directory, environment, readOnly);
        if (
            executionData.HasOutstandingDelegate(session, root)
        )
            throw new InvalidOperationException("child_session_busy");
        executionData.AssignSession(child, session);
        if (profile != null)
            Profiles.PinProfile(session, profile);
        checkouts.RequestCheckout(root, session);
        if (child == root)
            return;
        sessionCheckouts.Acquire(root, dispatch: false);
        ledgerSessions.AcquireContext(child);
    }

    private ChildSession ResolveSelection(string parent, ChildSession selection)
    {
        string Value(string key) =>
            ledgerSessions.ReadContext(ledgerSessions.ContextId(parent), "vars.session." + key)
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
            || ledgerSessions.DelegatedReadOnly(parent)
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
            checkouts.IsClosedChild(session)
        )
            throw new InvalidOperationException("child_session_closed");
        if (
            checkouts.GetEnvironmentBySession(session)
            != environment
        )
            throw new InvalidOperationException("child_environment_mismatch");
        if (
            !checkouts.MatchesWorkspace(session, directory, readOnly)
        )
            throw new InvalidOperationException("child_workspace_mismatch");
        if (environment != null)
        {
            Resource resource = Catalog.Resources.Single(
                r =>
                r.Type == "environment" && r.Id == environment);
            if (
                checkouts.GetRevisionBySession(session)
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
                resourceAccess.DemandResource(parent, "workspace", workspace);
                resourceAccess.DemandResource(child, "workspace", workspace);
            }
        }
    }
}
