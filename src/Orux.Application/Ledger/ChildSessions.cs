using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerSessions
{
    // The nearest explicit session owns resource selection. Invocation ancestry,
    // cancellation, scope and accounting always use the original execution tree.
    internal string SessionRun(string run) =>
        executionData.ReadSessionRun(run)
        ?? executionData.TraceParent(run).SingleOrDefault()?.Root ?? run;

    /// <summary>Gets the directory that the parent delegated.</summary>
    public string? WorkspaceDirectory(string run) =>
        queries.Get<WorkspaceDirectoryQuery, string?>(
            new WorkspaceDirectoryQuery(run)).Require();

    internal bool DelegatedReadOnly(string run) =>
        checkouts.IsReadOnly(SessionRun(run));

    internal List<string> OutstandingDelegates(string root) =>
        executionData.OutstandingDelegates(root);

    /// <summary>Lists child sessions and optionally closes an idle child.</summary>
    public object ChildSessions(string owner, string parent, string? close) =>
        commands.Send<ChildSessionsCommand, object>(
            new ChildSessionsCommand(owner, parent, close)).Require();

    internal static void ValidateChildDirectory(string? directory)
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
