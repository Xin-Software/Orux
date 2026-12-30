using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.BeliefRevision;
using static Orux.Application.Ledger.BrainInbox;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed class Settlement(
    IBrainStore brainData,
    ICommandBus commands,
    IQueryBus queries,
    LedgerRunLifecycle runs,
    ProcedureAuthority learning,
    ExecutionLimits limits,
    DecisionRecovery decisionRecovery,
    AllowanceWait allowanceWait)
{
    internal bool SettleBrain(BrainReceipt pending)
    {
        Run run = runs.Get("local", pending.RunId!);
        if (!IsTerminal(run.State) || learning.PublishingProcedure(run.RunId))
            return false;
        if (!queries.Get<GrantCurrentQuery, bool>(
            new GrantCurrentQuery(EventGrant(pending.EventId))).Require())
        {
            _ = commands.Send<RejectBrainEventCommand, int>(
                new(pending.EventId, "unauthorized", Retry: true)).Require();
            return true;
        }
        string? reply = run.Result is { ValueKind: JsonValueKind.String } text
            ? text.GetString() : null;
        if (decisionRecovery.RecoverDecision(pending, run) is string saved)
            return SettleDecision(pending, run, saved);
        if (run.State == "failed" && allowanceWait.AwaitAllowance(pending, run))
            return true;
        if (run.State != "completed" || string.IsNullOrWhiteSpace(reply))
        {
            _ = commands.Send<RejectBrainEventCommand, int>(
                new RejectBrainEventCommand(pending.EventId, run.State, Retry: true)).Require();
            return true;
        }
        if (IsLearning(pending.EventId))
            return commands.Send<SaveCandidateCommand, bool>(
                new SaveCandidateCommand(pending.EventId, reply)).Require();
        BrainDisposition disposition = BrainDisposition.Read(reply);
        if (disposition.State == "failed")
        {
            _ = commands.Send<RejectBrainEventCommand, int>(
                new RejectBrainEventCommand(
                    pending.EventId,
                    disposition.Reason!,
                    Retry: false)).Require();
            return true;
        }
        if (disposition.State == "deferred")
            CheckDeferral(pending.EventId);
        return commands.Send<CommitDispositionCommand, bool>(
            new CommitDispositionCommand(pending, run, disposition)).Require();
    }

    private bool SettleDecision(BrainReceipt item, Run run, string saved)
    {
        try
        {
            return commands.Send<CommitDispositionCommand, bool>(
                new CommitDispositionCommand(item, run, BrainDisposition.Read(saved))).Require();
        }
        catch (ApiError error)
        {
            if (error.Message != "attention_capacity")
            {
                _ = commands.Send<RejectBrainEventCommand, int>(
                    new(item.EventId, error.Message, Retry: true)).Require();
                return true;
            }
            // Leave the decision intact. A change in capacity retries settlement only.
            _ = commands.Send<SettleDecisionCommand, int>(
            new SettleDecisionCommand(item, run)).Require();
            return true;
        }
    }

    private void CheckDeferral(string id)
    {
        if (EventGrant(id) != null)
            throw new ApiError(403, "grant_deferral_forbidden");
        if (limits.Weekly is { Operating: true } && IsOperatorEvent(id))
            return;
        if (Convert.ToInt32(
            brainData.GetAttemptsByEvent(id)) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    internal bool RetryReview(string id, string reason) =>
        IsReview(id) && brainData.RetryReview(
                            id,
                            reason,
                            DateTimeOffset.UtcNow.AddSeconds(2).ToString("O"));
}
