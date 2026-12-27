namespace Orux.Application.Ledger;

public sealed partial class EventIngressStore
{
    private readonly LedgerSession writer;
    private readonly Func<LedgerRunLifecycle> getRuns;

    internal EventIngressStore(
        LedgerSession writer,
        Func<LedgerRunLifecycle> getRuns)
    {
        this.writer = writer;
        this.getRuns = getRuns;
    }

    internal LedgerRunLifecycle Runs => getRuns();
}
