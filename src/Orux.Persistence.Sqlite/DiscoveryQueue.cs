using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string DiscoveryPrefix = " discovery ";

    internal static bool IsDiscovery(string id) =>
        id.StartsWith(DiscoveryPrefix, StringComparison.Ordinal);

    private void InitializeDiscovery() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS opportunity_cues(
            origin TEXT PRIMARY KEY,reason TEXT NOT NULL,presented TEXT,seen INTEGER DEFAULT 0);
        CREATE INDEX IF NOT EXISTS cue_visibility ON opportunity_cues(seen);
        CREATE TABLE IF NOT EXISTS discovery_config(
            singleton INTEGER PRIMARY KEY CHECK(singleton=1), revision TEXT NOT NULL,
            paused INTEGER NOT NULL, hourly INTEGER NOT NULL, overflow INTEGER DEFAULT 0,
            intake TEXT DEFAULT 'automatic'
        );
        CREATE TABLE IF NOT EXISTS discovery_items(
            id TEXT PRIMARY KEY,origin TEXT NOT NULL,reason TEXT NOT NULL,subject TEXT,
            reference TEXT,revision INTEGER,parent TEXT,interest TEXT,
            created INTEGER NOT NULL,due INTEGER NOT NULL,state TEXT NOT NULL DEFAULT 'pending',
            run TEXT,attempts INTEGER NOT NULL DEFAULT 0,detail TEXT,
            step INTEGER NOT NULL DEFAULT 0,failures INTEGER NOT NULL DEFAULT 0,checkpoint TEXT,
            UNIQUE(origin,reason,reference,revision)
        );
        CREATE INDEX IF NOT EXISTS discovery_due ON discovery_items(state,due);
        CREATE UNIQUE INDEX IF NOT EXISTS experiment_reference ON discovery_items(reference)
            WHERE reason='prediction';
        CREATE TRIGGER IF NOT EXISTS experiment_status AFTER UPDATE OF state ON discovery_items
        WHEN NEW.reason='prediction' AND NEW.state!='done' BEGIN
            UPDATE brain_inbox SET state=CASE WHEN NEW.state IN ('failed','uncertain','discarded')
                THEN NEW.state ELSE 'background' END
            WHERE event=NEW.reference AND state!='ignored';
        END;
        CREATE TRIGGER IF NOT EXISTS discovery_abandon AFTER UPDATE OF state ON discovery_items
        WHEN NEW.state IN ('discarded','expired','failed','uncertain') BEGIN
            UPDATE discovery_items SET state='discarded',interest=NULL
            WHERE state='staged' AND parent=NEW.id;
        END;
        CREATE TABLE IF NOT EXISTS discovery_cues(
            item TEXT NOT NULL,origin TEXT NOT NULL,reason TEXT NOT NULL,
            PRIMARY KEY(item,origin)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS discovery_members(
            event TEXT PRIMARY KEY REFERENCES focus_episodes(event),item TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS opportunity_members ON discovery_members(item);
        CREATE TABLE IF NOT EXISTS discovery_runs(
            run TEXT PRIMARY KEY REFERENCES runs(id),item TEXT NOT NULL
        ) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS discovery_attempts ON discovery_runs(item);
        CREATE TABLE IF NOT EXISTS discovery_presented(
            run TEXT,item TEXT,PRIMARY KEY(run,item)
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS discovery_signals(
            item TEXT PRIMARY KEY,document TEXT,revision INTEGER,relevance TEXT,seen TEXT
        );
        CREATE UNIQUE INDEX IF NOT EXISTS signal_once ON discovery_signals(document,revision);
        """);

    private static long DiscoveryTime => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private sealed record Opportunity(
        string Origin,
        string Reason,
        string Reference = "",
        long Revision = 0,
        string? Parent = null,
        string? Interest = null);

    // The settlement transaction owns delivery. Terminal rows retain deduplication keys.
    private string? OfferDiscovery(Opportunity work)
    {
        if (work.Reason != "prediction"
            && writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return null;
        // Store the original deduplication key even when all dispatch slots are occupied.
        bool full = writer.Discovery.DiscoveryItems.ReadOfferDiscoveryState() != null;
        string state = full ? "backlog" : "pending";
        string id = Guid.NewGuid().ToString("N");
        int added = writer.Discovery.DiscoveryItems.InsertOfferDiscovery(
                        id,
                        work.Origin,
                        work.Reason,
                        work.Reference,
                        work.Revision,
                        work.Parent,
                        work.Interest,
                        DiscoveryTime,
                        work.Reason == "interest" ? "staged" : state);
        if (added != 0 && full)
            writer.Discovery.DiscoveryConfig.UpdateOfferDiscovery();
        return writer.Discovery.DiscoveryItems.ReadOfferDiscovery(
                   work.Origin,
                   work.Reason,
                   work.Reference,
                   work.Revision) as string;
    }

    private bool AgentIntake() =>
        writer.Discovery.DiscoveryConfig.ReadAgentIntake() is "agent";

    private void OfferFinding(BrainReceipt item, StoredDocument document)
    {
        if (document.Name == FindingType && IsOperatorEvent(item.EventId) && !AgentIntake())
            OfferDiscovery(new(item.EventId, "finding", document.Id, document.Revision));
    }

    // The inbox settlement trigger activates root interests before we offer the block.
    private bool PendingInvestigation(string origin) =>
        writer.Discovery.DiscoveryItems.ReadPendingInvestigation(origin) != null;

    internal void OfferExperience(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.State != "handled"
            || writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return;
        if (IsReview(item.EventId))
        {
            OfferReview(item, disposition);
            return;
        }
        if (!IsOperatorEvent(item.EventId))
            return;
        if (AgentIntake())
            RecordOpportunity(item);
        else if (Conversation.ClosedBlock(item.EventId))
        {
            if (!PendingInvestigation(item.EventId))
                OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        }
        else if (ReviewRelationship(item.EventId))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        else if (writer.Conversation.FocusEpisodes.HasEvent(item.EventId) != null)
            QueueEpisode(item.EventId);
        else if (HasCommand(item))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        writer.Discovery.DiscoverySignals.UpdateOfferExperience(item.EventId, item.RunId);
    }

    // Preserve the operational receipt without inventing a subject or retaining the dialogue.
    private bool HasCommand(BrainReceipt item, bool failedOnly = false) =>
        writer.Dispatch.LocalCalls.ReadHasCommand(item.RunId, failedOnly) != null;

    // Combine up to four ordinary turns before admission. Never append to a claimed page.
    private void QueueEpisode(string origin)
    {
        if (writer.Discovery.DiscoveryMembers.HasEvent(origin) != null)
            return;
        string? id =
            writer.Discovery.DiscoveryItems.ReadQueueEpisode(origin) as string
                ?? OfferDiscovery(new(origin, "experience"));
        if (id != null)
            writer.Discovery.DiscoveryMembers.InsertQueueEpisode(origin, id);
    }

    private bool DiscoveryMember(string item, string eventId) =>
        writer.Discovery.DiscoveryMembers.ReadDiscoveryMember(item, eventId) != null;

    private void OfferReview(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.Evaluation != "contradicted" && disposition.Reason != "improvement"
            && !Reconsidering(item.EventId))
            return;
        if (writer.Promise.BrainPromises.ReadOfferReview(ReviewId(item.EventId)) is string origin)
        {
            if (AgentIntake())
                RecordReviewCue(origin, item);
            else
                OfferDiscovery(new(origin, "observation", item.EventId));
        }
    }

    private void OfferReduction(string id)
    {
        if (AgentIntake())
            return;
        if (writer.Discovery.DiscoveryConfig.ReadOfferReduction() == null)
            return;
        if (writer.Conversation.FocusEpisodes.ReadOfferReduction(id) is string origin)
            QueueEpisode(origin);
    }

    private string? DiscoveryOrigin(string eventId) =>
        writer.Discovery.DiscoveryItems.ReadDiscoveryOrigin(
                                DiscoveryItem(eventId)) as string;
}
