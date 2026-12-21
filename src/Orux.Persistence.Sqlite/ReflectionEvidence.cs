using System.Text.Json;
using System.Text.Json.Nodes;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Derive every run from the authorised subject page. Never accept model-supplied run IDs.
    internal object ReflectionEvidence(HistoryPage page, BrainReceipt? current)
    {
        lock (writer.Sync)
        {
            IEnumerable<(string EventId, string RunId)> sources = page.Turns
                .Reverse().Select(t => (t.EventId, t.RunId));
            if (current != null)
                sources = sources.Prepend((current.EventId, current.RunId!));
            int budget = EvidenceBudget - 64;
            var items = new List<object>();
            foreach ((string eventId, string run) in sources)
            {
                object evidence = RunEvidence(eventId, run, budget);
                budget -= Capacity.SerializedSize(evidence) + 1;
                if (budget < 0 || items.Count >= 8)
                    return new { items, more = true };
                items.Add(evidence);
            }
            return new { items, more = false };
        }
    }

    private static int EvidenceBudget => Math.Min(
        16384,
        Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 4
    );

    internal object Investigate(BrainReceipt item, JsonObject request)
    {
        lock (writer.Sync)
        {
            if (Activation(item.RunId!).External)
                throw new ApiError(403, "forbidden");
            string id = (string?)request["eventId"] ?? item.EventId;
            if (IsDiscovery(item.EventId))
            {
                string? origin = DiscoveryOrigin(item.EventId);
                if (id == item.EventId)
                    id = origin ?? throw new ApiError(403, "outside_discovery_scope");
                if (id != origin && !DiscoveryMember(item.Text, id))
                    throw new ApiError(403, "outside_discovery_scope");
            }
            string run = id == item.EventId ? item.RunId! : EvidenceRun(item, id);
            object result = request["callId"] is { } key
                ? ObservationPage(run, key.GetValue<string>(), request)
                : RunEvidence(
                    id,
                    run,
                    EvidenceBudget,
                    (string?)request["cursor"],
                    (string?)request["childCursor"]
                );
            if (Capacity.SerializedSize(result) > EvidenceBudget)
                throw new ApiError(413, "evidence_page_too_large");
            return result;
        }
    }

    private string EvidenceRun(BrainReceipt item, string id)
    {
        if (IsDiscovery(item.EventId) && writer.Scalar(
            """
            SELECT b.run FROM discovery_items d JOIN brain_inbox b ON d.origin=b.event
            WHERE d.run=$0 AND d.origin=$1 AND d.state='running' AND d.reason='experience'
                AND d.reference=b.run AND b.state='handled'
            """,
            item.RunId,
            id
        ) is string run)
            return run;
        return RetainedRun(id);
    }

    private string RetainedRun(string id) =>
        writer.Scalar(
            """
            SELECT b.run FROM focus_episodes JOIN brain_inbox b USING(event)
            WHERE event=$0 AND instr(event,' ')=0 AND b.state='handled'
            """,
            id
        ) as string ?? throw new ApiError(404, "unknown_experience");

    private object ObservationPage(string run, string call, JsonObject request)
    {
        ToolValueEvidence result = ToolEvidence("local", run, call);
        int offset = (int?)request["offset"] ?? 0;
        if (offset is < 0 or > 131072)
            throw new ApiError(422, "invalid_evidence_offset");
        bool artifact = (bool?)request["artifact"] ?? false;
        string availability = result.Availability;
        string? value = null;
        if (artifact && captureEvidence && availability == "available")
        {
            value = ArtifactText(run, call);
            if (value == null)
                availability = "missing_or_expired";
        }
        else if (!artifact)
            value = ResultText(result);
        else if (!captureEvidence)
            availability = "unavailable";
        int size = Math.Clamp((EvidenceBudget - 512) / 12, 1, 1024);
        string? excerpt = value == null ? null :
            string.Concat(value.EnumerateRunes().Skip(offset).Take(size));
        bool more = value?.EnumerateRunes().Skip(offset + size).Any() == true;
        return new
        {
            runId = run,
            callId = call,
            artifact,
            availability,
            offset,
            excerpt,
            truncated = more || availability == "truncated",
            nextOffset = more ? offset + size : (int?)null,
        };
    }

    // Reserve room for the index before adding excerpts. Prefer recent observations
    // when a large early result would otherwise hide a later corrective action.
    private object RunEvidence(
        string eventId,
        string run,
        int budget,
        string? cursor = null,
        string? childCursor = null
    )
    {
        RecordPage<ToolInvocationRecord> calls = ToolInvocations("local", run, cursor, 8);
        RecordPage<Invocation> children = ChildInvocations("local", run, childCursor, 4);
        ToolInvocationRecord[] registered = calls.Items
            .Where(c => c.Kind == "registered").ToArray();
        object[] tools = registered.Select(
            c => (object)new
            {
                c.Id,
                c.Tool,
                c.Status,
                c.Process?.ExitCode,
                availability = c.ResultEvidence,
                truncated = true,
            }
        ).ToArray();
        bool omitted = false;
        object Page() => new
        {
            eventId,
            runId = run,
            state = Get("local", run).State,
            tools,
            children = children.Items.Select(
                c => new
                {
                    runId = c.Child,
                    c.State,
                    excerpt = c.Output == null ? null
                        : Excerpt(Catalog.Secrets.Redact(c.Output), 256),
                    truncated = c.Output?.Length > 256,
                }
            ).ToArray(),
            nextCursor = calls.NextCursor,
            nextChildCursor = children.NextCursor,
            more = omitted || calls.NextCursor != null || children.NextCursor != null,
        };
        int remaining = budget - Capacity.SerializedSize(Page());
        for (int i = tools.Length - 1; i >= 0; i--)
        {
            object detail = CallEvidence(registered[i]);
            int extra = Capacity.SerializedSize(detail) - Capacity.SerializedSize(tools[i]);
            if (extra > remaining)
            {
                omitted = true;
                continue;
            }
            tools[i] = detail;
            remaining -= extra;
        }
        return Page();
    }

    private string? ResultText(ToolValueEvidence result) =>
        result.Value is JsonElement body
            ? JsonSerializer.Serialize(Catalog.Secrets.Redact(body)) : null;

    private object CallEvidence(ToolInvocationRecord call)
    {
        ToolValueEvidence result = ToolEvidence("local", call.ExecutionId, call.Id);
        string? value = ResultText(result);
        return new
        {
            call.Id,
            call.Tool,
            call.Status,
            call.Process?.ExitCode,
            forecasts = CallForecasts(call.ExecutionId, call.Id),
            result.Availability,
            excerpt = value == null ? null : Excerpt(value, 768),
            truncated = value?.Length > 768 || result.Availability == "truncated",
            artifact = captureEvidence && result.Availability == "available"
                ? ArtifactExcerpt(call.ExecutionId, call.Id) : null,
        };
    }

    private List<object> CallForecasts(string run, string call) =>
        writer.Rows<object>(
            """
            SELECT p.id,created,json_extract(proposal,'$.prediction'),
                json_extract(proposal,'$.confidence'),json_extract(proposal,'$.criteria'),
                json_extract(proposal,'$.action.key'),evaluation,f.reported,
                json_extract(proposal,'$.intention'),f.command_comparison,
                json_extract(proposal,'$.procedure'),json_extract(proposal,'$.desiredOutcome')
            FROM brain_promises p JOIN action_observations f ON f.id=p.id
            WHERE p.source=$0 AND f.call=$1 ORDER BY p.rowid LIMIT 4
            """,
            row => new
            {
                id = row.GetString(0),
                created = row.GetString(1),
                prediction = Catalog.Secrets.Redact(row.GetString(2)),
                confidence = row.GetInt64(3),
                criteria = Catalog.Secrets.Redact(row.GetString(4)),
                key = Text(row, 5),
                evaluation = Text(row, 6),
                reported = Integer(row, 7),
                intention = Text(row, 8) is string plan ? Catalog.Secrets.Redact(plan) : null,
                commandComparison = Text(row, 9),
                desiredOutcome = Text(row, 11) is string goal ? Catalog.Secrets.Redact(goal) : null,
                procedure = JsonSerializer.Deserialize<JsonElement>(Text(row, 10) ?? "null"),
            },
            run,
            call
        );

    private object? ArtifactExcerpt(string run, string call) =>
        ArtifactText(run, call) is string text
            ? new { id = call, excerpt = Excerpt(text, 384), truncated = text.Length > 384 }
            : null;

    private string? ArtifactText(string run, string call) =>
        writer.Rows(
            "SELECT body FROM tool_artifacts WHERE run=$0 AND id=$1 AND expires>$2",
            r => Catalog.Secrets.Redact(r.GetString(0)),
            run,
            call,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        ).SingleOrDefault();
}
