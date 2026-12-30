using Orux.Core;
using static Orux.Application.Ledger.ConversationAttention;
using static Orux.Application.Ledger.MemoryRecallIndex;

namespace Orux.Application.Ledger;

/// <summary>Provides brain stimulus operations.</summary>
public sealed class BrainStimulus
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly ConversationAttention Attention;
    private readonly DocumentLibrary Documents;
    private readonly LearningReads learningReads;
    private readonly RecallIndexReader indexReader;
    private readonly BrainStimulusReader brainStimulusReader;

    internal BrainStimulus(
        ICommandBus commands,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        ConversationAttention Attention,
        DocumentLibrary Documents,
        LearningReads learningReads,
        RecallIndexReader indexReader,
        BrainStimulusReader brainStimulusReader)
    {
        this.commands = commands;
        this.queries = queries;
        this.synchronization = synchronization;
        this.Attention = Attention;
        this.Documents = Documents;
        this.learningReads = learningReads;
        this.indexReader = indexReader;
        this.brainStimulusReader = brainStimulusReader;
    }

    /// <summary>Retrieves the stimulus.</summary>
    public (string, BrainEvidence[]) RecallStimulus(
        BrainReceipt item,
        string query,
        DocumentMatches matches,
        BrainSettings settings,
        string? consult = null,
        bool retain = true,
        string evidenceOrder = "",
        bool retrieve = false,
        bool dialogue = false,
        GraphMode mode = GraphMode.Direct)
    {
        lock (synchronization.Sync)
        {
            if (retrieve)
                matches = Documents.GraphDocuments(matches, settings.RecallLimit, mode);
            Candidate[] candidates =
                indexReader.RankedEvidence(query, matches, settings.RecallLimit);
            if (dialogue && settings.HistoryLimit > 0)
                candidates =
                [
                    .. candidates,
                    .. Attention.DialogueMatches(item, query, settings.RecallLimit, mode),
                ];
            Candidate[] selected = SelectEvidence(
                candidates,
                settings.RecallLimit,
                evidenceOrder);
            BrainEvidence[] sources = selected.Select(c => c.Source).ToArray();
            object? other = consult
                == null ? null : queries.Get<ContextHistoryQuery, HistoryPage>(
                    new ContextHistoryQuery(
                        consult,
                        After: 0,
                        Archive: false,
                        PendingOnly: false,
                        Current: null)).Require();
            string stimulus = brainStimulusReader.Stimulus(
                item,
                retrieve ? null : queries.Get<AttentionQuery, AttentionView?>(
                    new AttentionQuery(item, settings.HistoryLimit)).Require(),
                selected,
                other,
                matches.SemanticComplete);
            if (item.RunId != null && !retrieve)
                _ = commands.Send<RecallStimulusCommand, int>(
            new RecallStimulusCommand(item, retain)).Require();
            learningReads.RecordLearningReads(
                item,
                selected.Select(c => c.Content).OfType<StoredDocument>());
            return (Attention.WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }
}
