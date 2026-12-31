using static Orux.Application.Conversations.FocusHistory;
using static Orux.Application.Recall.EvidenceSelection;

namespace Orux.Application.Brain;

/// <summary>Provides brain stimulus operations.</summary>
public sealed class BrainStimulus
{
    private readonly ICommandBus commands;
    private readonly IQueryBus queries;
    private readonly ILedgerSynchronization synchronization;
    private readonly DialogueRecall Attention;
    private readonly DocumentLibrary Documents;
    private readonly LearningReads learningReads;
    private readonly RecallIndexReader indexReader;
    private readonly BrainStimulusReader brainStimulusReader;

    internal BrainStimulus(
        ICommandBus commands,
        IQueryBus queries,
        ILedgerSynchronization synchronization,
        DialogueRecall Attention,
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
            if (dialogue && settings.HistoryLimit > 0 && AllowDialogue())
                candidates =
                [
                    .. candidates,
                    .. Attention.DialogueMatches(item, query, settings.RecallLimit, mode),
                ];
            Candidate[] selected = SelectEvidence(
                candidates,
                settings.RecallLimit,
                evidenceOrder);
            Candidate[] delivered = selected;
            if (retrieve && DiscoveryEvents.Preview && BrainInbox.IsOperatorEvent(item.EventId))
                delivered = selected.Where(c => c.Content is not StoredDocument doc
                    || doc.Id == query).ToArray();
            BrainEvidence[] sources = delivered.Select(c => c.Source).ToArray();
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
                delivered.Select(c => c.Content).OfType<StoredDocument>());
            return (Attention.WithDialogue(stimulus, selected, mode == GraphMode.Expand), sources);
        }
    }

    private static bool AllowDialogue() =>
        !ExperienceWindows.KnowledgeOnly && !ExperienceWindows.Compact;
}
