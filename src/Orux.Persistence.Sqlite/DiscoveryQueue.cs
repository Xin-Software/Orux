using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private const string DiscoveryPrefix = " discovery ";

    internal static bool IsDiscovery(string id) =>
        id.StartsWith(DiscoveryPrefix, StringComparison.Ordinal);

    private void InitializeDiscovery()
    {
        CreateDiscoveryTables();
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('discovery_config') WHERE name='intake'"
        ) == null)
            writer.Exec("ALTER TABLE discovery_config ADD COLUMN intake TEXT DEFAULT 'automatic'");
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('discovery_items') WHERE name='step'"
        ) == null)
            writer.Exec(
                """
                ALTER TABLE discovery_items ADD COLUMN step INTEGER NOT NULL DEFAULT 0;
                ALTER TABLE discovery_items ADD COLUMN failures INTEGER NOT NULL DEFAULT 0;
                UPDATE discovery_items SET failures=attempts WHERE state='pending';
                UPDATE discovery_items SET state='staged' WHERE state='pending' AND parent IN (
                    SELECT id FROM discovery_items WHERE state!='done');
                """
            );
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('discovery_items') WHERE name='checkpoint'"
        ) == null)
            writer.Exec("ALTER TABLE discovery_items ADD COLUMN checkpoint TEXT");
    }

    private void CreateDiscoveryTables() => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS opportunity_cues(
            origin TEXT PRIMARY KEY,reason TEXT NOT NULL,presented TEXT,seen INTEGER DEFAULT 0);
        CREATE INDEX IF NOT EXISTS cue_visibility ON opportunity_cues(seen);
        CREATE TABLE IF NOT EXISTS discovery_config(
            singleton INTEGER PRIMARY KEY CHECK(singleton=1), revision TEXT NOT NULL,
            paused INTEGER NOT NULL, hourly INTEGER NOT NULL, overflow INTEGER DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS discovery_items(
            id TEXT PRIMARY KEY,origin TEXT NOT NULL,reason TEXT NOT NULL,subject TEXT,
            reference TEXT,revision INTEGER,parent TEXT,interest TEXT,
            created INTEGER NOT NULL,due INTEGER NOT NULL,state TEXT NOT NULL DEFAULT 'pending',
            run TEXT,attempts INTEGER NOT NULL DEFAULT 0,detail TEXT,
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
        """
    );

    private static long DiscoveryTime => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private sealed record Opportunity(
        string Origin,
        string Reason,
        string Reference = "",
        long Revision = 0,
        string? Parent = null,
        string? Interest = null
    );

    // The settlement transaction owns delivery. Terminal rows retain deduplication keys.
    private string? OfferDiscovery(Opportunity work)
    {
        if (work.Reason != "prediction"
            && writer.Scalar("SELECT 1 FROM discovery_config") == null)
            return null;
        // Store the original deduplication key even when all dispatch slots are occupied.
        bool full = writer.Scalar(
            """
            SELECT 1 FROM discovery_items WHERE state IN ('pending','running')
            AND due<=unixepoch() LIMIT 1 OFFSET 255
            """
        ) != null;
        string state = full ? "backlog" : "pending";
        string id = Guid.NewGuid().ToString("N");
        int added = writer.Exec(
            """
            INSERT OR IGNORE INTO discovery_items(
                id,origin,reason,reference,revision,parent,interest,created,due,state,subject)
            VALUES($0,$1,$2,$3,$4,$5,$6,$7,$7,$8,(SELECT focus FROM focus_episodes WHERE event=$1))
            """,
            id,
            work.Origin,
            work.Reason,
            work.Reference,
            work.Revision,
            work.Parent,
            work.Interest,
            DiscoveryTime,
            work.Reason == "interest" ? "staged" : state
        );
        if (added != 0 && full)
            writer.Exec("UPDATE discovery_config SET overflow=overflow+1");
        return writer.Scalar(
            """
            SELECT id FROM discovery_items
            WHERE origin=$0 AND reason=$1 AND reference=$2 AND revision=$3
            """,
            work.Origin,
            work.Reason,
            work.Reference,
            work.Revision
        ) as string;
    }

    private bool AgentIntake() =>
        writer.Scalar("SELECT intake FROM discovery_config") is "agent";

    private void OfferFinding(BrainReceipt item, StoredDocument document)
    {
        if (document.Name == FindingType && IsOperatorEvent(item.EventId) && !AgentIntake())
            OfferDiscovery(new(item.EventId, "finding", document.Id, document.Revision));
    }

    // The inbox settlement trigger activates root interests before we offer the block.
    private bool PendingInvestigation(string origin) => writer.Scalar(
        """
        SELECT 1 FROM discovery_items WHERE origin=$0 AND reason='interest'
            AND parent IS NULL AND attempts=0 AND state IN ('pending','backlog')
        """,
        origin
    ) != null;

    internal void OfferExperience(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.State != "handled"
            || writer.Scalar("SELECT 1 FROM discovery_config") == null)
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
        else if (ClosedBlock(item.EventId))
        {
            if (!PendingInvestigation(item.EventId))
                OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        }
        else if (ReviewRelationship(item.EventId))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        else if (writer.Scalar(
            "SELECT 1 FROM focus_episodes WHERE event=$0",
            item.EventId
        ) != null)
            QueueEpisode(item.EventId);
        else if (HasCommand(item))
            OfferDiscovery(new(item.EventId, "experience", item.RunId!));
        writer.Exec(
            """
            UPDATE discovery_signals SET seen=$0
            WHERE seen IS NULL AND item IN (
                SELECT item FROM discovery_presented WHERE run=$1)
            """,
            item.EventId,
            item.RunId
        );
    }

    // Preserve the operational receipt without inventing a subject or retaining the dialogue.
    private bool HasCommand(BrainReceipt item, bool failedOnly = false) => writer.Scalar(
        """
        SELECT 1 FROM local_calls c JOIN process_results p ON p.call=c.id
        WHERE c.run=$0 AND c.tool='shell' AND (NOT $1 OR p.exit_code!=0) LIMIT 1
        """,
        item.RunId,
        failedOnly
    ) != null;

    // Combine up to four ordinary turns before admission. Never append to a claimed page.
    private void QueueEpisode(string origin)
    {
        if (writer.Scalar("SELECT 1 FROM discovery_members WHERE event=$0", origin) != null)
            return;
        string? id = writer.Scalar(
            """
            SELECT d.id FROM discovery_items d
            JOIN focus_episodes e ON e.event=d.origin AND e.archived=0
            JOIN focus_episodes n ON n.event=$0 AND n.focus=e.focus AND n.archived=0
            WHERE d.state IN ('pending','backlog') AND d.attempts=0 AND d.reason='experience'
                AND (SELECT count(*) FROM discovery_members WHERE item=d.id)<4
                AND NOT EXISTS(SELECT 1 FROM local_calls c JOIN brain_inbox b ON b.run=c.run
                    WHERE b.event IN ($0,d.origin))
            ORDER BY d.rowid DESC LIMIT 1
            """,
            origin
        ) as string ?? OfferDiscovery(new(origin, "experience"));
        if (id != null)
            writer.Exec("INSERT INTO discovery_members VALUES($0,$1)", origin, id);
    }

    private bool DiscoveryMember(string item, string eventId) => writer.Scalar(
        "SELECT 1 FROM discovery_members WHERE item=$0 AND event=$1",
        item,
        eventId
    ) != null;

    private void OfferReview(BrainReceipt item, BrainDisposition disposition)
    {
        if (disposition.Evaluation != "contradicted" && disposition.Reason != "improvement"
            && !Reconsidering(item.EventId))
            return;
        if (writer.Scalar(
            """
            SELECT o.event FROM brain_promises p JOIN brain_origins o ON p.source=o.run
            JOIN focus_episodes e ON e.event=o.event WHERE p.id=$0
            """,
            ReviewId(item.EventId)
        ) is string origin)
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
        if (writer.Scalar("SELECT 1 FROM discovery_config") == null)
            return;
        if (writer.Scalar(
            """
            SELECT event FROM focus_episodes WHERE focus=$0 AND archived=0
                AND processed=0 AND instr(event,' ')=0 ORDER BY seq DESC LIMIT 1
            """,
            id
        ) is string origin)
            QueueEpisode(origin);
    }

    private string? DiscoveryOrigin(string eventId) => writer.Scalar(
        """
        SELECT origin FROM discovery_items d JOIN brain_inbox b ON b.event=d.origin
        LEFT JOIN focus_episodes e ON e.event=d.origin
        WHERE d.id=$0 AND instr(origin,' ')=0 AND (e.event IS NOT NULL
            OR (d.reason='experience' AND d.reference=b.run AND b.state='handled'))
        """,
        DiscoveryItem(eventId)
    ) as string;
}
