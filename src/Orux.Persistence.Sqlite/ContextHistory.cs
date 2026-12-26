using static Orux.Persistence.Sqlite.ConversationAttention;
using Orux.Application;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention
{
    internal sealed record Observation(
        long Seq,
        string EventId,
        string Message,
        string Reply,
        bool Evaluated,
        bool Archived,
        string RunId);

    internal sealed record HistoryPage(
        string Id,
        string Objective,
        long Revision,
        string Level,
        string Cue,
        Observation[] Turns,
        bool More);

    internal HistoryPage NewSubject(string id, BrainReceipt? item)
    {
        if (item == null || !SelectedSubject(item, id))
            throw new ApiError(404, "unknown_context");
        long revision = writer.Conversation.WorkingMemory.GetRevisionById(id) as long? ?? 0;
        string objective = writer.Queries.Get<RouteFocusQuery, (string Id, string Objective)>(
            new RouteFocusQuery(item)).Value.Objective;
        return new(id, objective, revision, "new", "", [], false);
    }

    internal bool SelectedSubject(BrainReceipt item, string id) =>
        writer.Conversation.FocusPins.ReadSelectedSubject(item.EventId, id, item.RunId) != null;

    internal object ManageFocus(BrainReceipt item, JsonObject request, bool retire)
    {
        string id = Fields.Key((string?)request["contextId"]);
        long expected = (long?)request["expectedRevision"]
            ?? throw new ApiError(422, "missing_revision");
        string level = retire ? "retired" : (string?)request["level"] ?? "condensed";
        if (!retire && level is not ("reduced" or "condensed"))
            throw new ApiError(422, "invalid_representation");
        string[] events = request["events"]?.Deserialize<string[]>() ?? [];
        string summary = (string?)request["summary"] ?? "";
        var replacement = new Replacement(id, expected, level, summary, events);
        _ = writer.Commands.Send<CommitLearningCommand, StoredDocument[]>(
            new CommitLearningCommand(item, [], replacement, null, null)).Value;
        return new { contextId = id, revision = expected + 1, level };
    }

    // The caller commits learning and replacement in the same write transaction.
    internal void ReplaceFocus(Replacement replacement, BrainReceipt? active = null)
    {
        (string id, long expected, string level, string summary, string[] events) = replacement;
        bool includesCurrent = active != null && events.LastOrDefault() == active.EventId;
        if (includesCurrent)
            CheckpointExperience(active!, id);
        else if (active != null && SelectedSubject(active, id))
            EnsureSubject(active, id);
        VerifyReplacement(id, expected, active?.EventId);
        ValidateRepresentation(level, summary);
        List<string> pending = writer.Conversation.FocusEpisodes.ReplaceFocus(id);
        if (includesCurrent)
            pending.Add(active!.EventId);
        if (events.Length > 32 || !pending.Take(events.Length).SequenceEqual(events))
            throw new ApiError(409, "invalid_checkpoint");
        if (pending.Count > events.Length && (level != "reduced" || events.Length == 0))
            throw new ApiError(409, "invalid_checkpoint");
        writer.Conversation.FocusEpisodes.UpdateReplaceFocus(
            id,
            JsonSerializer.Serialize(events),
            level);
        StoreRepresentation(id, level, summary);
        VerifyDetailLimit();
    }

    private void ValidateRepresentation(string level, string summary)
    {
        if (level is not ("reduced" or "condensed" or "retired"))
            throw new ApiError(422, "invalid_representation");
        if (summary.Length > 4096 || summary.Contains('\0')
            || (level != "retired" && string.IsNullOrWhiteSpace(summary)))
            throw new ApiError(422, "invalid_representation");
        Catalog.Secrets.Reject(summary);
    }

    // Carry the checkpoint across recovery without recording a proposal as a settled reply.
    private void CheckpointExperience(BrainReceipt item, string id)
    {
        if (!SelectedSubject(item, id) || Journal.Decision(item) == null)
            throw new ApiError(409, "invalid_checkpoint");
        if (!Procedures.ProcedureCommitted(item.RunId!))
        {
            writer.Execute("SAVEPOINT check_disposition");
            Journal.ApplyCommitments(item, BrainDisposition.Read(Journal.Decision(item)!));
            writer.Execute("ROLLBACK TO check_disposition; RELEASE check_disposition");
        }
        writer.Conversation.FocusPins.UpdateCheckpointExperience(item.EventId);
        EnsureSubject(item, id);
    }

    private void EnsureSubject(BrainReceipt item, string id) =>
        writer.Conversation.WorkingMemory.InsertEnsureSubject(
            id,
            writer.Queries.Get<RouteFocusQuery, (string Id, string Objective)>(
                new RouteFocusQuery(item)).Value.Objective,
            Now());

    internal void VerifyDetailLimit()
    {
        AttentionLimit limits = writer.Queries.Get<LimitsForAttentionQuery, AttentionLimit>(
            new LimitsForAttentionQuery()).Value;
        if (OverCapacity(limits))
            throw new ApiError(409, "attention_capacity");
    }

    private bool OverCapacity(AttentionLimit limits) =>
        writer.Conversation.WorkingMemory.ReadOverCapacity(limits.Contexts, limits.DetailBytes)
            != null;

    internal void VerifyReplacement(string id, long expected, string? activeEvent = null)
    {
        if (writer.Conversation.WorkingMemory.ReadVerifyReplacement(id, expected) == null)
            throw new ApiError(409, "context_changed");
        if (writer.Conversation.FocusPins.ReadVerifyReplacement(id, activeEvent) != null)
            throw new ApiError(409, "context_active");
    }
}

internal sealed record ContextHistoryQuery(
    string Id,
    long After,
    bool Archive,
    bool PendingOnly,
    BrainReceipt? Current)
    : IQuery<HistoryPage>;

internal sealed class ContextHistoryHandler(
    SqliteWriteContext writer,
    ConversationAttention ledger)
    : QueryHandler<ContextHistoryQuery, HistoryPage>
{
    /// <inheritdoc />
    protected override HistoryPage Execute(ContextHistoryQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
        {
            HistoryPage page =
                writer.Conversation.WorkingMemory.ContextHistory(id, message.Archive)
                    .Select(r => new HistoryPage(
                        id,
                        r.Objective,
                        r.Revision,
                        r.Level,
                        r.Cue,
                        [],
                        false)).SingleOrDefault() ?? ledger.NewSubject(id, message.Current);
            List<Observation> rows = writer.Conversation.FocusEpisodes.ContextHistory(
                                id,
                                message.After,
                                message.Archive,
                                message.PendingOnly).Select(r => new Observation(
                                    r.Seq,
                                    r.Event,
                                    r.Message,
                                    r.Reply,
                                    r.Processed,
                                    r.Archived,
                                    r.Run)).ToList();
            int budget = Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 2;
            Observation[] turns = rows.Take(32).TakeWhile(
                row => (budget -= JsonSerializer.SerializeToUtf8Bytes(row).Length) >= 0).ToArray();
            if (rows.Count > 0 && turns.Length == 0)
                throw new ApiError(413, "context_turn_too_large");
            return page with { Turns = turns, More = rows.Count > turns.Length };
        }
    }
}

internal sealed record CurrentExperienceQuery(
    BrainReceipt Item,
    HistoryPage Page)
    : IQuery<object?>;

internal sealed class CurrentExperienceHandler(
    SqliteWriteContext writer,
    ConversationAttention ledger)
    : QueryHandler<CurrentExperienceQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(CurrentExperienceQuery message)
    {
        BrainReceipt item = message.Item;
        HistoryPage page = message.Page;
        lock (writer.Sync)
        {
            if (!ledger.SelectedSubject(item, page.Id))
                return null;
            BrainDisposition? decision = ledger.Journal.Decision(item) is string saved
                ? BrainDisposition.Read(saved) : null;
            return new
            {
                item.EventId,
                item.RunId,
                contextId = page.Id,
                message = item.Text,
                checkpointEligible = decision != null && !page.More && page.Turns.Length < 32,
                proposedReply = decision?.Reply,
                decision,
                item.Sources,
            };
        }
    }
}

internal sealed record ReviewFocusCommand(Replacement Replacement)
    : ICommand<List<Focus>>;

internal sealed class ReviewFocusHandler(ConversationAttention ledger)
    : CommandHandler<ReviewFocusCommand, List<Focus>>
{
    /// <inheritdoc />
    protected override List<Focus> Execute(ReviewFocusCommand message)
    {
        Replacement replacement = message.Replacement;
        ledger.ReplaceFocus(replacement);
        return ledger.WorkingContexts();
    }
}
