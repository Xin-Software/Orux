using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.ToolCommands;

internal sealed record StageToolApprovalCommand(
    string Run,
    string Visit,
    string Block,
    Resource Tool,
    JsonElement Arguments,
    string? OperationId)
    : ICommand<int>;

internal sealed class StageToolApprovalHandler(
    DispatchTables dispatchTables,
    ExecutionTables executionTables,
    LedgerStorage writer,
    LedgerToolOperations ledger)
    : ICommandHandler<StageToolApprovalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(StageToolApprovalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string id = message.OperationId ?? message.Visit;
        (string? proposal, string? digest) = ledger.ToolProposal(
            run,
            id,
            message.Tool,
            message.Arguments);
        executionTables.BlockQuestions.InsertStageToolApproval(
            id,
            run,
            message.Block,
            "Approve " + message.Tool.Id + " once?",
            proposal,
            "[\"approve\",\"reject\"]",
            Now(),
            DateTimeOffset.UtcNow.AddHours(
                1).ToString(
                    "O"),
            message.Visit);
        dispatchTables.ToolApprovals.InsertStageToolApproval(id, digest);
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
