using static Orux.Application.Conversations.FocusHistory;
using static Orux.Application.Exploration.DiscoveryEvents;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Learning;

internal sealed class ReflectionEvidence(
    IDiscoveryReader discovery,
    IConversationReader conversation,
    IPromiseReader promises,
    IDispatchReader dispatch,
    Catalog Catalog,
    ToolEvidenceReader tools,
    ToolInvocationsReader invocations,
    ChildInvocationsReader childrenReader,
    IRunReader runs,
    EvidencePolicy policy)
{
    internal static int EvidenceBudget => Math.Min(
        16384,
        Math.Min(Capacity.Current.ValueBytes, Capacity.Current.RequestBytes) / 4);

    internal string EvidenceRun(BrainReceipt item, string id)
    {
        if (IsDiscovery(item.EventId)
            && discovery.ReadEvidenceRun(item.RunId, id) is string run)
            return run;
        return RetainedRun(id);
    }

    private string RetainedRun(string id) =>
        conversation.ReadRetainedRun(id)
            ?? throw new ApiError(404, "unknown_experience");

    internal object ObservationPage(string run, string call, JsonObject request)
    {
        ToolValueEvidence result = tools.Read(new("local", run, call));
        int offset = (int?)request["offset"] ?? 0;
        if (offset is < 0 or > 131072)
            throw new ApiError(422, "invalid_evidence_offset");
        bool artifact = (bool?)request["artifact"] ?? false;
        string availability = result.Availability;
        string? value = null;
        if (artifact && policy.Capture && availability == "available")
        {
            value = ArtifactText(run, call);
            if (value == null)
                availability = "missing_or_expired";
        }
        else if (!artifact)
            value = ResultText(result);
        else if (!policy.Capture)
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
    internal object RunEvidence(
        string eventId,
        string run,
        int budget,
        string? cursor = null,
        string? childCursor = null)
    {
        RecordPage<ToolInvocationRecord> calls = invocations.Read(new("local", run, cursor, 8));
        RecordPage<Invocation> children = childrenReader.Read(new("local", run, childCursor, 4));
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
            }).ToArray();
        bool omitted = false;
        object Page() => new
        {
            eventId,
            runId = run,
            state = runs.RequireRun("local", run).State,
            tools,
            children = children.Items.Select(
                c => new
                {
                    runId = c.Child,
                    c.State,
                    excerpt = c.Output == null ? null
                        : Excerpt(Catalog.Secrets.Redact(c.Output), 256),
                    truncated = c.Output?.Length > 256,
                }).ToArray(),
            nextCursor = calls.NextCursor,
            nextChildCursor = children.NextCursor,
            more = omitted || calls.NextCursor != null || children.NextCursor != null,
        };
        int remaining = budget - Capacity.SerializedSize(Page());
        for (int i = tools.Length - 1;
            i >= 0;
            i--)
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
        ToolValueEvidence result = tools.Read(new("local", call.ExecutionId, call.Id));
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
            artifact = policy.Capture && result.Availability == "available"
                ? ArtifactExcerpt(call.ExecutionId, call.Id) : null,
        };
    }

    private List<object> CallForecasts(string run, string call) =>
        promises.CallForecasts(run, call).Select(row => (object)new
        {
            id = row.Id,
            created = row.Created,
            prediction = Catalog.Secrets.Redact(row.Prediction),
            confidence = row.Confidence,
            criteria = Catalog.Secrets.Redact(row.Criteria),
            key = row.TaskKey,
            evaluation = row.Evaluation,
            reported = row.Reported,
            intention = row.Intention is string plan ? Catalog.Secrets.Redact(plan) : null,
            commandComparison = row.CommandComparison,
            desiredOutcome = row.DesiredOutcome
                is string goal ? Catalog.Secrets.Redact(goal) : null,
            procedure = JsonSerializer.Deserialize<JsonElement>(row.Procedure ?? "null"),
        }).ToList();

    private object? ArtifactExcerpt(string run, string call) =>
        ArtifactText(run, call) is string text
            ? new { id = call, excerpt = Excerpt(text, 384), truncated = text.Length > 384 }
            : null;

    private string? ArtifactText(string run, string call) =>
        dispatch.ArtifactText(
            run,
            call,
            DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                .Select(r => Catalog.Secrets.Redact(r)).SingleOrDefault();
}
