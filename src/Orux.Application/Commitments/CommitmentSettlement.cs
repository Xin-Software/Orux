using Orux.Core;
using static Orux.Application.Brain.BrainInbox;
using static Orux.Application.RunManagement.RunDispatch;

namespace Orux.Application.Commitments;

internal sealed class CommitmentSettlement(
    IPromiseStore promiseData,
    CommitmentPlanning planning)
{
    private void SavePlan(BrainReceipt pending, BrainDisposition disposition)
    {
        if (!IsOperatorEvent(pending.EventId))
            throw new ApiError(403, "forbidden");
        if (disposition.Promise != null)
            planning.InsertPromise(pending, pending.EventId, disposition.Promise);
        foreach (Obligation record in disposition.Obligations ?? [])
            planning.InsertPromise(pending, record.Id, record.Proposal);
    }

    internal void SettlePromise(BrainReceipt pending, BrainDisposition disposition)
    {
        if (disposition.Promise != null || disposition.ResolvePromise != null
            || disposition.Obligations is { Length: > 0 })
        {
            SavePlan(pending, disposition);
            if (disposition.ResolvePromise is { } id)
                ConfirmDelivery(id, pending, "open");
        }
        if (IsReview(pending.EventId) && disposition.State == "handled")
        {
            string id = ReviewId(pending.EventId);
            if (!Reconsidering(pending.EventId))
                ConfirmDelivery(id, pending, "queued");
            if (disposition.Evaluation is { } outcome)
                EvaluatePrediction(id, outcome);
        }
        else if (disposition.Evaluation != null)
            throw new ApiError(403, "forbidden");
    }

    internal void ConfirmDelivery(string id, BrainReceipt receipt, string state)
    {
        CommitmentDelivery? change = promiseData.LoadStatus(id)?.Deliver(
            receipt.ConversationId,
            state,
            receipt.EventId);
        if (change == null || !promiseData.Save(change, Now()))
            throw new ApiError(409, "promise_conflict");
    }

    internal void EvaluatePrediction(string id, string outcome)
    {
        if (!CommitmentStatus.ValidOutcome(outcome))
            throw new ApiError(422, "invalid_evaluation");
        if (promiseData.LoadStatus(id) is not { CanEvaluate: true } status
            || !promiseData.Evaluate(status, outcome, Now()))
            throw new ApiError(409, "prediction_unresolved_or_closed");
    }
}
