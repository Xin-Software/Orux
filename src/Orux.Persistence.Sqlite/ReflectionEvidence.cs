using System.Text.Json;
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
            int budget = Math.Min(
                16384,
                Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 4
            );
            var items = new List<object>();
            foreach ((string eventId, string run) in sources)
            {
                object evidence = RunEvidence(eventId, run);
                budget -= JsonSerializer.SerializeToUtf8Bytes(evidence).Length;
                if (budget < 0 || items.Count >= 8)
                    return new { items, more = true };
                items.Add(evidence);
            }
            return new { items, more = false };
        }
    }

    private object RunEvidence(string eventId, string run)
    {
        RecordPage<ToolInvocationRecord> calls = ToolInvocations("local", run, limit: 8);
        RecordPage<Invocation> children = ChildInvocations("local", run, limit: 4);
        return new
        {
            eventId,
            runId = run,
            state = Get("local", run).State,
            tools = calls.Items.Where(c => c.Kind == "registered").Select(CallEvidence).ToArray(),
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
            more = calls.NextCursor != null || children.NextCursor != null,
        };
    }

    private object CallEvidence(ToolInvocationRecord call)
    {
        ToolValueEvidence result = ToolEvidence("local", call.ExecutionId, call.Id);
        string? value = result.Value is JsonElement body
            ? JsonSerializer.Serialize(Catalog.Secrets.Redact(body)) : null;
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
            SELECT id,created,json_extract(proposal,'$.prediction'),
                json_extract(proposal,'$.confidence'),json_extract(proposal,'$.criteria'),
                json_extract(proposal,'$.action.key'),evaluation
            FROM brain_promises WHERE source=$0 AND json_extract(proposal,'$.action.callId')=$1
            ORDER BY rowid LIMIT 4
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
            },
            run,
            call
        );

    private object? ArtifactExcerpt(string run, string call) =>
        writer.Rows(
            """
            SELECT body FROM tool_artifacts WHERE run=$0 AND id=$1 AND expires>$2
            """,
            r =>
            {
                string text = Catalog.Secrets.Redact(r.GetString(0));
                return new
                {
                    id = call,
                    excerpt = Excerpt(text, 384),
                    truncated = text.Length > 384,
                };
            },
            run,
            call,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        ).SingleOrDefault();
}
