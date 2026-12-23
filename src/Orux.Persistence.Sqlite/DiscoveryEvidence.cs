using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal object DiscoveryView(BrainReceipt item)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        lock (writer.Sync)
        {
            var source = writer.Rows(
                """
                SELECT d.id,d.origin,d.reason,d.subject,d.reference,d.revision,d.parent,d.interest,
                    CASE WHEN e.event IS NOT NULL THEN substr(b.message,1,512) END,
                    CASE WHEN e.event IS NOT NULL THEN substr(b.reply,1,512) END,
                    CASE WHEN e.event IS NOT NULL OR (d.reason='experience'
                        AND d.reference=b.run AND b.state='handled') THEN b.run END,
                    coalesce(d.checkpoint,d.detail)
                FROM discovery_items d JOIN brain_inbox b ON b.event=d.origin
                LEFT JOIN focus_episodes e ON e.event=b.event
                WHERE d.run=$0 AND d.state='running'
                """,
                r => new
                {
                    Id = r.GetString(0),
                    Origin = r.GetString(1),
                    Reason = r.GetString(2),
                    Subject = Text(r, 3),
                    Reference = r.GetString(4),
                    Revision = r.GetInt64(5),
                    Parent = Text(r, 6),
                    Interest = Text(r, 7),
                    Message = Text(r, 8),
                    Reply = Text(r, 9),
                    Run = Text(r, 10),
                    Previous = Text(r, 11),
                },
                item.RunId
            ).SingleOrDefault() ?? throw new ApiError(409, "discovery_inactive");
            return new
            {
                stage = "discovery",
                itemId = source.Id,
                activation = item.EventId,
                progress = DiscoveryProgress(source.Id),
                assessments = Assessments(""),
                source.Origin,
                originEffort = ExperienceEffort(source.Origin),
                priorOpportunities = PriorOpportunities(source.Id),
                source.Subject,
                related = writer.Rows(
                    """
                    SELECT b.event,b.run,substr(message,1,256),substr(reply,1,256)
                    FROM discovery_members m JOIN brain_inbox b USING(event)
                    WHERE m.item=$0 AND m.event!=$1 ORDER BY m.rowid LIMIT 3
                    """,
                    r => new
                    {
                        eventId = r.GetString(0),
                        runId = r.GetString(1),
                        message = r.GetString(2),
                        reply = Text(r, 3),
                    },
                    source.Id,
                    source.Origin
                ),
                source.Reason,
                source.Parent,
                source.Previous,
                source.Message,
                source.Reply,
                selectedReminders = source.Run == null ? null : writer.Rows(
                    """
                    SELECT id,revision FROM memory_presentations WHERE run=$0
                    ORDER BY id,revision LIMIT 4
                    """,
                    r => new { id = r.GetString(0), revision = r.GetInt64(1) },
                    source.Run
                ),
                interest = source.Interest == null ? null : JsonNode.Parse(source.Interest),
                review = ReviewDetails(source.Reference),
                improvement = source.Reason == "observation"
                    ? ImprovementEvidence(source.Reference) : null,
                finding = source.Reason == "finding"
                    ? FindingCue(item, source.Reference, source.Revision) : null,
                observation = source.Run == null ? null
                    : RunEvidence(source.Origin, source.Run, Math.Min(4096, EvidenceBudget)),
            };
        }
    }

    private string? ImprovementEvidence(string reference)
    {
        const string query = """
            SELECT reply FROM brain_inbox
            WHERE event=$0 AND state='handled' AND reason='improvement'
            """;
        return writer.Scalar(query, reference) is string text
            ? Excerpt(Catalog.Secrets.Redact(text), 512) : null;
    }

    private object DiscoveryProgress(string item) => new
    {
        documents = writer.Rows(
            """
            SELECT l.id,l.revision FROM brain_inbox b
            JOIN learned_documents l ON l.activation=b.event
            JOIN documents d USING(id,revision) WHERE b.thread=' discovery ' AND b.message=$0
            ORDER BY l.rowid DESC LIMIT 8
            """,
            r => new { id = r.GetString(0), revision = r.GetInt64(1) },
            item
        ),
        relationships = writer.Scalar(
            "SELECT count(*) FROM relationship_changes WHERE item=$0",
            item
        ),
        signal = writer.Scalar("SELECT 1 FROM discovery_signals WHERE item=$0", item) != null,
        followup = writer.Scalar("SELECT id FROM discovery_items WHERE parent=$0", item),
    };

    private object? FindingCue(BrainReceipt item, string id, long revision)
    {
        if (CurrentDocument(new("local", true), id) != revision)
            return null;
        StoredDocument current = ReadDocument("local", id);
        if (current.EvidenceEvents == null)
            return null;
        RecordLearningReads(item, [current]);
        return new
        {
            id,
            revision,
            excerpt = Excerpt(current.Payload.GetRawText(), 384),
            count = current.EvidenceEvents.Length + (current.References?.Length ?? 0),
            references = current.References?.Select(r => r.Reference).Take(4),
        };
    }

    private string ValidateInterest(JsonObject request)
    {
        string priority = (string?)request["priority"] ?? "normal";
        if (priority is not ("high" or "normal" or "low" or "dormant"))
            throw new ApiError(422, "invalid_priority");
        if ((string?)request["opportunity"] is { } key
            && (string.IsNullOrWhiteSpace(key) || key.Length > 96))
            throw new ApiError(422, "invalid_assessment");
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (text.Length > 1536 || string.IsNullOrWhiteSpace((string?)request["topic"])
            || string.IsNullOrWhiteSpace((string?)request["motivation"]))
            throw new ApiError(422, "invalid_interest");
        return text;
    }

    internal object RequestInterest(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
        AssessInterest(request);
        string text = ValidateInterest(request);
        return writer.Write(
            () =>
            {
                string origin = item.EventId;
                string? parent = null;
                if (IsDiscovery(origin))
                {
                    parent = item.Text;
                    origin = writer.Scalar(
                        """
                        SELECT origin FROM discovery_items
                        WHERE id=$0 AND state='running' AND run=$1
                        """,
                        parent,
                        item.RunId
                    ) as string ?? throw new ApiError(409, "discovery_inactive");
                    CheckTangent(origin, parent, text);
                }
                else if (writer.Scalar(
                    "SELECT 1 FROM brain_inbox WHERE event=$0 AND state='running' AND run IS $1",
                    origin,
                    item.RunId
                ) == null)
                    throw new ApiError(409, "brain_changed");
                string id = OfferDiscovery(
                    new(origin, "interest", parent ?? "", Parent: parent, Interest: text)
                ) ?? throw new ApiError(409, "discovery_unavailable");
                if ((string?)writer.Scalar(
                    "SELECT interest FROM discovery_items WHERE id=$0",
                    id
                ) != text)
                    throw new ApiError(409, "interest_conflict");
                if (parent != null)
                    writer.Exec(
                        """
                        UPDATE discovery_items SET created=min(created,
                            (SELECT created FROM discovery_items WHERE id=$1)) WHERE id=$0
                        """,
                        id,
                        parent
                    );
                else if (AgentIntake())
                    AttachOpportunities(id, item.RunId!);
                return new { itemId = id };
            }
        );
    }

    // One branch per parent. A tangent cannot restart its own topic or extend its lifetime.
    private void CheckTangent(string origin, string parent, string text)
    {
        if (writer.Scalar(
            """
            SELECT 1 FROM discovery_items WHERE origin=$0 AND interest IS NOT NULL
                AND parent IS NOT $1 AND lower(trim(json_extract(interest,'$.topic')))=
                    lower(trim(json_extract($2,'$.topic')))
            """,
            origin,
            parent,
            text
        ) != null)
            throw new ApiError(409, "interest_cycle");
    }

    // Reconsideration changes the assessment, never the number of contributing roots.
    internal object FindAssessments(string query)
    {
        lock (writer.Sync)
            return Assessments(query);
    }

    private object Assessments(string query) => writer.Rows(
        """
        WITH notes AS (
            SELECT rowid AS seq,origin,json_extract(interest,'$.opportunity') AS topic,
                json_extract(interest,'$.motivation') AS rationale,
                json_extract(interest,'$.priority') AS priority,
                json_extract(interest,'$.decision') AS decision
            FROM discovery_items WHERE reason='interest' AND interest IS NOT NULL
                AND instr(lower(json_extract(interest,'$.opportunity')),lower($0))>0
                AND EXISTS(SELECT 1 FROM brain_inbox WHERE event=origin AND state='handled')
                AND state IN ('pending','backlog','running','done')
                AND json_extract(interest,'$.opportunity') IS NOT NULL
        )
        SELECT substr(topic,1,96),substr(rationale,1,192),priority,count(DISTINCT origin),
            origin,max(seq),decision FROM notes GROUP BY topic
        ORDER BY lower(topic)=lower($0) DESC,max(seq) DESC LIMIT 4
        """,
        r => new
        {
            opportunity = r.GetString(0),
            motivation = r.GetString(1),
            priority = Text(r, 2) ?? "normal",
            origins = r.GetInt32(3),
            latestOrigin = r.GetString(4),
            decision = Text(r, 6),
            lastEffort = ExperienceEffort(r.GetString(4)),
        },
        query
    );

    private static bool HasSupport(StoredDocument doc) =>
        doc.EvidenceEvents is { Length: > 0 } || doc.References is { Length: > 0 };

    internal object Signal(BrainReceipt item, JsonObject request)
    {
        if (!IsDiscovery(item.EventId))
            throw new ApiError(403, "discovery_required");
        string id = Fields.Key((string?)request["id"]);
        string relevance = (string?)request["relevance"] ?? "";
        if (string.IsNullOrWhiteSpace(relevance) || relevance.Length > 256)
            throw new ApiError(422, "invalid_signal");
        Catalog.Secrets.Reject(relevance);
        return writer.Write(
            () =>
            {
                StoredDocument doc = ReadDocument("local", id);
                if (!HasSupport(doc) || !ReadRevision(item, doc)
                    || doc.Revision != (long?)request["revision"])
                    throw new ApiError(409, "evidence_conflict");
                int added = writer.Exec(
                    """
                    INSERT OR IGNORE INTO discovery_signals VALUES($0,$1,$2,$3,NULL)
                    """,
                    item.Text,
                    id,
                    doc.Revision,
                    relevance
                );
                return new { added };
            }
        );
    }

    internal object DiscoverySignals(BrainReceipt item) => writer.Write(
        () =>
        {
            var signals = writer.Rows(
                """
                SELECT s.item,s.document,s.revision,s.relevance FROM discovery_signals s
                JOIN documents d ON d.id=s.document AND d.revision=s.revision
                WHERE s.seen IS NULL ORDER BY s.rowid LIMIT 3
                """,
                r => new
                {
                    Item = r.GetString(0),
                    Id = r.GetString(1),
                    Revision = r.GetInt64(2),
                    Relevance = r.GetString(3),
                }
            );
            foreach (var s in signals)
                writer.Exec(
                    "INSERT OR IGNORE INTO discovery_presented VALUES($0,$1)",
                    item.RunId,
                    s.Item
                );
            return signals.Select(
                s => new { s.Relevance, evidence = FindingCue(item, s.Id, s.Revision) }
            ).ToArray();
        }
    );
}
