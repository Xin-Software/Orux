using Orux.Core;

namespace Orux.Application.Accounting;

internal sealed class OperatingAllowance(
    IUsageStore usageData,
    IBrainReader brainData,
    IExecutionStore executionData,
    AccountingReader accountingReader,
    ExecutionLimits limits)
{
    // Only the scheduler owns a hold. A model may legitimately use any reason as a checkpoint.

    // Yielding preserves admission until the cumulative active lease ends. Keep charge history
    // intact and let the scheduler renew the lease at the next affordable activation.
    internal void CheckOperatingLease(string run)
    {
        if (limits.Weekly is not { Operating: true })
            return;
        usageData.CheckLease(run, limits.RunAgeSeconds);
    }

    // Lifetime roots separate delegated work from synchronous calls, unlike BudgetRoot.
    internal bool AdmitOperating(string run)
    {
        if (limits.Weekly is not { Operating: true } policy)
            return true;
        string root = executionData.GetRootByChild(run) ?? run;
        if (usageData.HasRoot(root))
            return true;
        string stimulus =
            brainData.ReadAdmitOperating(root) ?? "run:" + root;
        long period = accountingReader.Period();
        if (!Admitted(stimulus) && !accountingReader.ReadBalance(period).AllowsNewWork(policy))
            return false;
        usageData.AdmitOperating(root, stimulus, period);
        return true;
    }

    internal bool Admitted(string stimulus) =>
        usageData.IsAdmitted(stimulus);

    internal bool OpenForNewWork() => limits.Weekly is not { Operating: true } policy
        || accountingReader.ReadBalance(accountingReader.Period()).AllowsNewWork(policy);

    internal bool CanDiscover(string item) => limits.Weekly is not { } policy
        || (accountingReader.ReadBalance(accountingReader.Period()).Ceiling(policy) == null
            && (Admitted("discovery:" + item) || OpenForNewWork()));
}
