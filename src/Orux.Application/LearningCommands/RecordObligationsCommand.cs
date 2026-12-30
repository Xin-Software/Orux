using System.Text.Json;
using Orux.Core;
using static Orux.Application.Brain.BrainInbox;

namespace Orux.Application.LearningCommands;

/// <summary>Requests the record obligations operation.</summary>
public sealed record RecordObligationsCommand(
    string RunId,
    JsonElement Obligations)
    : ICommand<object[]>;

internal sealed class RecordObligationsHandler(
    ActivationReader activationReader,
    PromisesReader promisesReader,

    CommitmentPlanning ledger)
    : ISyncCommandHandler<RecordObligationsCommand, object[]>
{
    /// <inheritdoc />
    public Result<object[]> Handle(RecordObligationsCommand message, CancellationToken cancellation)
    {
        BrainReceipt source =
            activationReader.Read(new ActivationQuery(message.RunId)).Item;
        if (!IsOperatorEvent(source.EventId))
            throw new ApiError(403, "forbidden");
        Obligation[] records = Obligation.Read(message.Obligations);
        foreach (Obligation record in records)
            ledger.InsertPromise(source, record.Id, record.Proposal);
        return Result<object[]>.Success(
            records.Select(
                record => promisesReader.Read(
                    new PromisesQuery(record.Id, Offset: 0, Limit: 100)).Single()).ToArray());
    }
}
