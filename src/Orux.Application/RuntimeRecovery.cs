namespace Orux.Application;

internal sealed class RuntimeRecovery(
    ICommandTransaction transaction,
    DialogueIndex index,
    ISessionStateStore sessions,
    SessionCheckouts checkouts,
    Catalog catalog,
    GrantAuthority access)
{
    internal void Run() =>
        transaction.ExecuteCommand(
            () =>
            {
                while (index.IndexDialogueLinks())
                {
                    // Complete the initial projection in bounded batches.
                }
                foreach (string root in sessions.InitializeCheckouts())
                    checkouts.ReleaseIfIdle(root);
                if (catalog.Access.RefreshEnvironments != null)
                    access.RecoverEnvironments();
                return Result<int>.Success(0);
            },
            default,
            false).Require();
}
