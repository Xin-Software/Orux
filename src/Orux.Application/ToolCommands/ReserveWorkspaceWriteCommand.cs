namespace Orux.Application.ToolCommands;

internal sealed record ReserveWorkspaceWriteCommand(
    string Run,
    string Call,
    string Workspace,
    int Bytes)
    : ICommand<int>;

internal sealed class ReserveWorkspaceWriteHandler(
    SessionTables sessionTables,
    LedgerToolOperations ledger)
    : ICommandHandler<ReserveWorkspaceWriteCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReserveWorkspaceWriteCommand message, CancellationToken cancellation)
    {
        string workspace = message.Workspace;
        if (ledger.SelectedWorkspace(
            message.Run,
            true) != workspace || message.Bytes is < 0 or > 8192)
            throw new InvalidOperationException("workspace_write_denied");
        sessionTables.WorkspaceUsage.InsertReserveWorkspaceWrite(workspace);
        if (sessionTables.WorkspaceUsage.UpdateReserveWorkspaceWrite(
            workspace,
            message.Bytes) != 1)
            throw new InvalidOperationException("workspace_write_quota");
        return Result<int>.Success(ledger.DispatchLocalCall(message.Run, message.Call));
    }
}
