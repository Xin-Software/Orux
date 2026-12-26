using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.RunCommands;

internal sealed record ExternalDecisionOutcomeCommand(
    string Run,
    string Key,
    string Outcome)
    : ICommand<int>;

internal sealed class ExternalDecisionOutcomeHandler(
    DispatchTables dispatchTables,
    LedgerStorage writer)
    : ICommandHandler<ExternalDecisionOutcomeCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(
        ExternalDecisionOutcomeCommand message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        dispatchTables.ExternalDecisions.UpdateExternalDecisionOutcome(
            run,
            message.Key,
            message.Outcome);
        dispatchTables.External.UpdateExternalDecisionOutcome(run, Now());
        writer.Changed(run);
        return Result<int>.Success(0);
    }
}
