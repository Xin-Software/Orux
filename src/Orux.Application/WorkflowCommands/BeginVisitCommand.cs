using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.WorkflowCommands;

internal sealed record BeginVisitCommand(
    string Run,
    string Visit,
    WorkflowRow Row)
    : ICommand<int>;

internal sealed class BeginVisitHandler(
    IExecutionStore executionStore,
    LedgerStorage writer)
    : ICommandHandler<BeginVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(BeginVisitCommand message, CancellationToken cancellation)
    {
        executionStore.InsertBeginVisit(
            message.Run,
            message.Visit,
            message.Row.Id,
            message.Row.Title,
            Now());
        writer.Changed(message.Run);
        return Result<int>.Success(Convert.ToInt32(
            executionStore.GetNumberByVisit(message.Visit)));
    }
}
