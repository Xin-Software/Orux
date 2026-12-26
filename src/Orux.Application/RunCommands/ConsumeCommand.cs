using Orux.Core;

namespace Orux.Application.RunCommands;

internal sealed record ConsumeCommand(string Parent, string Visit)
    : ICommand<List<Invocation>>;

internal sealed class ConsumeHandler(
    ReadInvocationsReader readInvocationsReader,
    ExecutionTables executionTables,
    LedgerStorage writer,
    WorkflowCalls ledger)
    : ICommandHandler<ConsumeCommand, List<Invocation>>
{
    /// <inheritdoc />
    public Result<List<Invocation>> Handle(ConsumeCommand message, CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        if (!ledger.Ready(parent, visit))
            throw new InvalidOperationException("call_not_ready");
        List<Invocation> receipts = readInvocationsReader.Read(new ReadInvocationsQuery(
                parent,
                visit,
                Bookmark: null,
                After: null,
                Limit: null));
        foreach (Invocation receipt in receipts)
        {
            if (receipt.State is ("completed" or "failed") && !ledger.InvocationPolicyCurrent(
                receipt.Child))
                throw new InvalidOperationException("call_authority_changed");
            writer.Changed(parent);
        }
        executionTables.Invocations.UpdateConsume(parent, visit);
        List<Invocation> settled = ledger.ReconcileCalls(
            parent,
            visit,
            receipts.Where(r => r.Child != r.Root).ToList());
        return Result<List<Invocation>>.Success(receipts.Select(
            r => r.Child == r.Root ? ledger.AdmissionReceipt(r)
                : settled.Single(s => s.Child == r.Child)).ToList());
    }
}
