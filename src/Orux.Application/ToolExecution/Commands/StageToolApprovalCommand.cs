using System.Text.Json;
using static Orux.Application.Runs.RunFacts;

namespace Orux.Application.ToolExecution.Commands;

internal sealed record StageToolApprovalCommand(
    string Run,
    string Visit,
    string Block,
    Resource Tool,
    JsonElement Arguments,
    string? OperationId)
    : ICommand<int>;

internal sealed class StageToolApprovalHandler(
    IDispatchStore dispatchStore,
    IInteractionStore questions,
    IExecutionChanges changes,
    ToolProposals toolProposals)
    : ISyncCommandHandler<StageToolApprovalCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(StageToolApprovalCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string id = message.OperationId ?? message.Visit;
        (string? proposal, string? digest) = toolProposals.ToolProposal(
            run,
            id,
            message.Tool,
            message.Arguments);
        questions.StageApprovalQuestion(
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
        dispatchStore.StageApproval(id, digest);
        changes.Changed(run);
        return Result<int>.Success(0);
    }
}
