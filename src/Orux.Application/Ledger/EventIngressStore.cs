namespace Orux.Application.Ledger;

internal sealed partial class EventIngressStore(
    LedgerSession writer,
    Func<LedgerRunLifecycle> getRuns)
{
    internal LedgerRunLifecycle Runs => getRuns();
}
