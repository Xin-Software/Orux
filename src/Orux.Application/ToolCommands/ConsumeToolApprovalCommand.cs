using System.Text.Json;
using Orux.Core;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.ToolCommands;

internal sealed record ConsumeToolApprovalCommand(
    string Run,
    string Call,
    Resource Tool,
    JsonElement Arguments)
    : ICommand<int>;

internal sealed class ConsumeToolApprovalHandler(
    Catalog Catalog,
    IDispatchStore dispatchStore,
    IExecutionChanges changes,
    LocalCallAdmission localCallAdmission,
    ToolProposals toolProposals)
    : ISyncCommandHandler<ConsumeToolApprovalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ConsumeToolApprovalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            throw new InvalidOperationException("tool_approval_required");
        string id = ToolInvocationScope.ApprovalId ?? block.Value.Visit;
        (string _, string? digest) =
            toolProposals.ToolProposal(run, id, message.Tool, message.Arguments);
        if (!localCallAdmission.OperationAdmitted(
            run) || !dispatchStore.ConsumeApproval(
                            message.Call,
                            digest,
                            id,
                            run,
                            Now(),
                            block.Value.Visit))
            throw new InvalidOperationException("tool_approval_required");
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
