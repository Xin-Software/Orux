using static Orux.Application.Recall.ReminderSelection;

namespace Orux.Application.Recall.Commands;

internal sealed record RemindersCommand(
    BrainReceipt Item,
    int Available,
    List<Reminder> Matches,
    BrainSettings Settings,
    int Allowance,
    string? Origin,
    string Profile)
    : ICommand<List<Reminder>>;

internal sealed class RemindersHandler(
    ExperienceSources Effort,
    ReminderPresentation ledger)
    : ISyncCommandHandler<RemindersCommand, List<Reminder>>
{
    /// <inheritdoc />
    public Result<List<Reminder>> Handle(RemindersCommand message, CancellationToken cancellation)
    {
        return Result<List<Reminder>>.Success(ledger.Present(
                message.Matches,
                message.Item.RunId ?? throw new InvalidOperationException("missing_run"),
                message.Settings.RecallLimit,
                message.Allowance,
                message.Available,
                cue => Effort.CitedHistory(cue, message.Origin, message.Profile)));
    }
}
