namespace Orux.Application.Accounting;

internal sealed class AllowanceWait(
    ICommandBus commands,
    IInvocationReader invocationData,
    BudgetPolicy Budget,
    IQueryBus queries)
{
    // A provider refusal before dispatch is safe to reconsider. An ambiguous effect is not.
    internal bool AwaitAllowance(BrainReceipt pending, Run run)
    {
        if (queries.Get<AmbiguousQuery, bool>(
            new(run.RunId)).Require()
            || !invocationData.HasExhaustedBudget(run.RunId))
            return false;
        long reset = Budget.WeeklyReset();
        return commands.Send<AwaitAllowanceCommand, bool>(
            new AwaitAllowanceCommand(pending, run, reset)).Require();
    }
}
