using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class WorkflowPolicy(
    IExecutionStore executionData,
    GrantAuthority Access,
    Catalog Catalog,
    ProcedureAuthority Procedures)
{
    internal bool InvocationPolicyCurrent(string run)
    {
        if (!Access.RunGrantCurrent(run))
            return false;
        List<(string Binding, string Revision, string Owner, string Parent)> bindings =
            executionData.InvocationPolicyCurrent(run).Select(r => (
                Binding: r.Binding,
                Revision: r.Contract,
                Owner: r.Owner,
                Parent: r.Parent)).ToList();
        return bindings.All(
            b =>
            Catalog.TryCallable(b.Binding, out CallableWorkflow? target)
            && Procedures.CallableAvailable(b.Parent, target)
            && b.Revision == target.Revision
            && Catalog.Permits(b.Owner, "workflow/" + target.Name));
    }

    internal long TreeActivityCharges(string run) => Convert.ToInt64(
        executionData.ReadTreeActivityCharges(executionData.BudgetRoot(run)));

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    internal long TreeToolAdmissions(string run) => Convert.ToInt64(
        executionData.CountTreeToolAdmissions(executionData.BudgetRoot(run)));
}
