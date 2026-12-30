namespace Orux.Application.Runs.Commands;

internal sealed record ConsumeCommand(string Parent, string Visit)
    : ICommand<List<Invocation>>;

internal sealed class ConsumeHandler(
    ReadInvocationsReader readInvocationsReader,
    IInvocationStore invocationData,
    IExecutionChanges changes,
    WorkflowPolicyReader workflowReader,
    InvocationSettlement invocationSettlement,
    AdmissionReceipts admissions)
    : ISyncCommandHandler<ConsumeCommand, List<Invocation>>
{
    /// <inheritdoc />
    public Result<List<Invocation>> Handle(ConsumeCommand message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        if (!invocationData.CanConsume(parent, visit))
            throw new InvalidOperationException("call_not_ready");
        List<Invocation> receipts = readInvocationsReader.Read(new ReadInvocationsQuery(
                parent,
                visit,
                Bookmark: null,
                After: null,
                Limit: null));
        foreach (Invocation receipt in receipts)
        {
            if (receipt.State is ("completed" or "failed")
                && !workflowReader.InvocationPolicyCurrent(
                receipt.Child))
                throw new InvalidOperationException("call_authority_changed");
            changes.Changed(parent);
        }
        invocationData.ConsumeCalls(parent, visit);
        List<Invocation> settled = invocationSettlement.ReconcileCalls(
            parent,
            visit,
            receipts.Where(r => r.Child != r.Root).ToList());
        return Result<List<Invocation>>.Success(receipts.Select(
            r => r.Child == r.Root ? admissions.Project(r)
                : settled.Single(s => s.Child == r.Child)).ToList());
    }
}
