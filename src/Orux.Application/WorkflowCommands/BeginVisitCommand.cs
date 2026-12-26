using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.WorkflowCommands;

internal sealed record BeginVisitCommand(
    string Run,
    string Visit,
    WorkflowRow Row)
    : ICommand<int>;

internal sealed class BeginVisitHandler(
    ExecutionTables executionTables,
    LedgerStorage writer)
    : ICommandHandler<BeginVisitCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(BeginVisitCommand message, CancellationToken cancellation)
    {
        executionTables.ActivityOccurrences.InsertBeginVisit(
            message.Run,
            message.Visit,
            message.Row.Id,
            message.Row.Title,
            Now());
        writer.Changed(message.Run);
        return Result<int>.Success(Convert.ToInt32(
            executionTables.ActivityOccurrences.GetNumberByVisit(message.Visit)));
    }
}
