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
                    CASE WHEN e.event IS NOT NULL THEN b.run END,coalesce(d.checkpoint,d.detail)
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
                source.Origin,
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
                interest = source.Interest == null ? null : JsonNode.Parse(source.Interest),
                review = ReviewDetails(source.Reference),
                finding = source.Reason == "finding"
                    ? FindingCue(item, source.Reference, source.Revision) : null,
                observation = source.Run == null ? null
                    : RunEvidence(source.Origin, source.Run, Math.Min(4096, EvidenceBudget)),
            };
        }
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

    internal object RequestInterest(BrainReceipt item, JsonObject request)
    {
        if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
            throw new ApiError(403, "forbidden");
        string text = request.ToJsonString();
        Catalog.Secrets.Reject(text);
        if (text.Length > 1536 || string.IsNullOrWhiteSpace((string?)request["topic"])
            || string.IsNullOrWhiteSpace((string?)request["motivation"]))
            throw new ApiError(422, "invalid_interest");
        return writer.Write(
            () =>
            {
                string origin = item.EventId;
                string? parent = null;
                if (IsDiscovery(origin))
                {
                    parent = item.Text;
                    origin = writer.Scalar(
                        "SELECT origin FROM discovery_items WHERE id=$0 AND parent IS NULL",
                        parent
                    ) as string ?? throw new ApiError(409, "interest_depth");
                }
                string id = OfferDiscovery(
                    new(origin, "interest", parent ?? "", Parent: parent, Interest: text)
                ) ?? throw new ApiError(409, "discovery_unavailable");
                if ((string?)writer.Scalar(
                    "SELECT interest FROM discovery_items WHERE id=$0",
                    id
                ) != text)
                    throw new ApiError(409, "interest_conflict");
                return new { itemId = id };
            }
        );
    }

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
