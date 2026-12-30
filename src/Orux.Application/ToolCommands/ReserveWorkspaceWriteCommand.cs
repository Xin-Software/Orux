namespace Orux.Application.ToolCommands;

internal sealed record ReserveWorkspaceWriteCommand(
    string Run,
    string Call,
    string Workspace,
    int Bytes)
    : ICommand<int>;

internal sealed class ReserveWorkspaceWriteHandler(
    ISessionStateStore sessionStore,
    LocalCallAdmission localCallAdmission,
    ResourceAccess resourceAccess)
    : ISyncCommandHandler<ReserveWorkspaceWriteCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ReserveWorkspaceWriteCommand message, CancellationToken cancellation)
    {
        string workspace = message.Workspace;
        if (resourceAccess.SelectedWorkspace(
            message.Run,
            true) != workspace || message.Bytes is < 0 or > 8192)
            throw new InvalidOperationException("workspace_write_denied");
        if (!sessionStore.ReserveWrite(workspace, message.Bytes))
            throw new InvalidOperationException("workspace_write_quota");
        return Result<int>.Success(localCallAdmission.DispatchLocalCall(message.Run, message.Call));
    }
}
