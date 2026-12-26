using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.ToolCommands;

internal sealed record ConsumeToolApprovalCommand(
    string Run,
    string Call,
    Resource Tool,
    JsonElement Arguments)
    : ICommand<int>;

internal sealed class ConsumeToolApprovalHandler(
    Catalog Catalog,
    DispatchTables dispatchTables,
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : ICommandHandler<ConsumeToolApprovalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ConsumeToolApprovalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            throw new InvalidOperationException("tool_approval_required");
        string id = ToolInvocationScope.ApprovalId ?? block.Value.Visit;
        (string _, string? digest) = ledger.ToolProposal(run, id, message.Tool, message.Arguments);
        if (!ledger.OperationAdmitted(
            run) || dispatchTables.ToolApprovals.UpdateConsumeToolApproval(
                            message.Call,
                            digest,
                            id,
                            run,
                            Now(),
                            block.Value.Visit) != 1)
            throw new InvalidOperationException("tool_approval_required");
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
