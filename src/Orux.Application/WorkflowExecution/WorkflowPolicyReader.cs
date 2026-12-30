using static Orux.Application.WorkflowExecution.WorkflowCalls;

namespace Orux.Application.WorkflowExecution;

internal sealed class WorkflowPolicyReader(
    IBrainReader brainData,
    IInvocationReader invocationData,
    IRunMetadataReader metadata,
    Catalog Catalog,
    GrantAccessReader grantAccessReader,
    ProcedureAuthorityReader procedureAuthorityReader)
{
    internal bool InvocationPolicyCurrent(string run)
    {
        if (!grantAccessReader.RunGrantCurrent(run))
            return false;
        List<(string Binding, string Revision, string Owner, string Parent)> bindings =
            invocationData.InvocationPolicyCurrent(run).Select(r => (
                Binding: r.Binding,
                Revision: r.Contract,
                Owner: r.Owner,
                Parent: r.Parent)).ToList();
        return bindings.All(
            b =>
            Catalog.TryCallable(b.Binding, out CallableWorkflow? target)
            && procedureAuthorityReader.CallableAvailable(b.Parent, target)
            && b.Revision == target.Revision
            && Catalog.Permits(b.Owner, "workflow/" + target.Name));
    }

    internal long TreeActivityCharges(string run) => Convert.ToInt64(
        metadata.ReadTreeActivityCharges(invocationData.BudgetRoot(run)));

    // Receipts are charged at admission, including failed/cancelled operations. Deterministic
    // child calls do not consume the model-tool budget. All callers hold writer's transaction.
    internal long TreeToolAdmissions(string run) => Convert.ToInt64(
        invocationData.CountTreeToolAdmissions(invocationData.BudgetRoot(run)));

    internal Initiator? FindInitiator(string run) =>
        brainData.FindInitiator(run)
            .Select(row => new Initiator(row.Event, row.Run)).SingleOrDefault();
}
