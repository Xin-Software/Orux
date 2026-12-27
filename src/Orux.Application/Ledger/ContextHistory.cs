using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

public sealed partial class ConversationAttention
{
    /// <summary>Carries observation data.</summary>
    public sealed record Observation(
        long Seq,
        string EventId,
        string Message,
        string Reply,
        bool Evaluated,
        bool Archived,
        string RunId);

    /// <summary>Carries history page data.</summary>
    public sealed record HistoryPage(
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

    /// <summary>Updates the current focus.</summary>
    public object ManageFocus(BrainReceipt item, JsonObject request, bool retire)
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
            writer.Storage.Preview(() =>
            Journal.ApplyCommitments(item, BrainDisposition.Read(Journal.Decision(item)!)));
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
