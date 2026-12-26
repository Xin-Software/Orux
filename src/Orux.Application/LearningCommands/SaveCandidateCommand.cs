namespace Orux.Application.LearningCommands;

internal sealed record SaveCandidateCommand(string Id, string Reply)
    : ICommand<bool>;

internal sealed class SaveCandidateHandler(
    BrainTables brainTables,
    BeliefRevision ledger)
    : ICommandHandler<SaveCandidateCommand, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(SaveCandidateCommand message, CancellationToken cancellation)
    {
        brainTables.BrainInbox.UpdateSaveCandidate(
            message.Id,
            ledger.CheckCandidate(message.Id, message.Reply));
        return Result<bool>.Success(true);
    }
}
