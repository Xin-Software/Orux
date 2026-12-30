using Orux.Core;

namespace Orux.Application.Sessions;

internal sealed partial class SessionOperations
{
    /// <summary>Gets the directory that the parent delegated.</summary>
    public string? WorkspaceDirectory(string run) =>
        queries.Get<WorkspaceDirectoryQuery, string?>(
            new WorkspaceDirectoryQuery(run)).Require();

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
}
