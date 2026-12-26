using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.BeliefRevision;
using static Orux.Persistence.Sqlite.BrainConfiguration;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed class Settlement(
    SqliteWriteContext writer,
    SqliteRunLifecycle runs,
    ProcedureAuthority learning,
    DecisionJournal journal,
    SqliteToolOperations tools,
    ExecutionLimits limits)
{
    internal bool SettleBrain(BrainReceipt pending)
    {
        Run run = runs.Get("local", pending.RunId!);
        if (!IsTerminal(run.State) || learning.PublishingProcedure(run.RunId))
            return false;
        if (!writer.Queries.Get<GrantCurrentQuery, bool>(
            new GrantCurrentQuery(EventGrant(pending.EventId))).Value)
        {
            _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                new RejectBrainEventCommand(pending.EventId, "unauthorized", Retry: true)).Value;
            return true;
        }
        string? reply = run.Result is { ValueKind: JsonValueKind.String } text
            ? text.GetString() : null;
        if (journal.RecoverDecision(pending, run) is string saved)
            return SettleDecision(pending, run, saved);
        if (run.State == "failed" && tools.AwaitAllowance(pending, run))
            return true;
        if (run.State != "completed" || string.IsNullOrWhiteSpace(reply))
        {
            _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                new RejectBrainEventCommand(pending.EventId, run.State, Retry: true)).Value;
            return true;
        }
        if (IsLearning(pending.EventId))
            return writer.Commands.Send<SaveCandidateCommand, bool>(
                new SaveCandidateCommand(pending.EventId, reply)).Value;
        BrainDisposition disposition = BrainDisposition.Read(reply);
        if (disposition.State == "failed")
        {
            _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                new RejectBrainEventCommand(
                    pending.EventId,
                    disposition.Reason!,
                    Retry: false)).Value;
            return true;
        }
        if (disposition.State == "deferred")
            CheckDeferral(pending.EventId);
        return writer.Commands.Send<CommitDispositionCommand, bool>(
            new CommitDispositionCommand(pending, run, disposition)).Value;
    }

    private bool SettleDecision(BrainReceipt item, Run run, string saved)
    {
        try
        {
            return writer.Commands.Send<CommitDispositionCommand, bool>(
                new CommitDispositionCommand(item, run, BrainDisposition.Read(saved))).Value;
        }
        catch (ApiError error)
        {
            if (error.Message != "attention_capacity")
            {
                _ = writer.Commands.Send<RejectBrainEventCommand, int>(
                    new RejectBrainEventCommand(item.EventId, error.Message, Retry: true)).Value;
                return true;
            }
            // Leave the decision intact. A change in capacity retries settlement only.
            _ = writer.Commands.Send<SettleDecisionCommand, int>(
            new SettleDecisionCommand(item, run)).Value;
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
            writer.Brain.BrainInbox.GetAttemptsByEvent(id)) >= 3)
            throw new ApiError(409, "deferral_limit");
    }

    internal bool RetryReview(string id, string reason) =>
        IsReview(id) && writer.Brain.BrainInbox.UpdateRetryReview(
                            id,
                            reason,
                            DateTimeOffset.UtcNow.AddSeconds(2).ToString("O")) == 1;
}

internal sealed record SettleDecisionCommand(BrainReceipt Item, Run Run)
    : ICommand<int>;

internal sealed class SettleDecisionHandler(SqliteWriteContext writer)
    : CommandHandler<SettleDecisionCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(SettleDecisionCommand message)
    {
        return writer.Brain.BrainInbox.UpdateSettleDecision(
            message.Item.EventId,
            message.Run.RunId);
    }
}

internal sealed record RejectBrainEventCommand(
    string? Id,
    string Reason,
    bool Retry)
    : ICommand<int>;

internal sealed class RejectBrainEventHandler(
    SqliteWriteContext writer,
    Settlement ledger)
    : CommandHandler<RejectBrainEventCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RejectBrainEventCommand message)
    {
        string? id = message.Id;
        string reason = message.Reason;
        id ??= writer.Brain.BrainInbox.ReadRejectBrainEventEvent() as string
                ?? writer.Brain.BrainInbox.ReadRejectBrainEvent() as string;
        if (id == null)
            return 0;
        bool uncertain = message.Retry && reason is "interrupted" or "uncertain";
        bool checkpoint = writer.Brain.BrainOrigins.ReadRejectBrainEvent(id) != null;
        if (message.Retry && !uncertain && !checkpoint && ledger.RetryReview(id, reason))
            return 1;
        if (writer.Brain.BrainInbox.UpdateRejectBrainEvent(
                uncertain ? "uncertain" : "failed",
                reason,
                id) == 0)
            return 0;
        BrainConfig config = writer.Brain.RequireBrain();
        if (!IsOperatorEvent(id))
            return 0;
        int failures = config.Failures + 1;
        return writer.Brain.StoreBrain(
            config with
            {
                Failures = failures,
                Enabled = config.Enabled && failures < 3 && !uncertain,
            });
    }
}
