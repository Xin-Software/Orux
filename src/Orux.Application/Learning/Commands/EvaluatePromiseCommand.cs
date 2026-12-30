namespace Orux.Application.Learning.Commands;

/// <summary>Requests the evaluate promise operation.</summary>
public sealed record EvaluatePromiseCommand(string Id, string Outcome)
    : ICommand<object>;

internal sealed class EvaluatePromiseHandler(
    PromisesReader promisesReader,
    ExperimentReviews learning,
    CommitmentSettlement ledger)
    : ISyncCommandHandler<EvaluatePromiseCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(EvaluatePromiseCommand message, CancellationToken cancellation)
    {
        string id = message.Id;
        ledger.EvaluatePrediction(id, message.Outcome);
        learning.FinishManualExperiment(id);
        return Result<object>.Success(
            promisesReader.Read(new PromisesQuery(id, Offset: 0, Limit: 100)).Single());
    }
}
