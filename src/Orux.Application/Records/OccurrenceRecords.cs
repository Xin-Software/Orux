using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using static Orux.Application.Records.ExecutionRecords;

namespace Orux.Application.Records;

internal sealed class OccurrenceRecords(
    IRunMetadataStore metadata,
    IActivityStore activities,
    IEvidenceStore evidenceData,
    Catalog Catalog,
    ExecutionLimits Limits,
    WorkflowPolicyReader workflowReader)
{
    internal void ChargeActivation(string run)
    {
        if (workflowReader.TreeActivityCharges(run) >= Limits.Activities)
            throw new InvalidOperationException("activity_limit");
        metadata.ChargeActivation(run);
    }

    // Only captured, redacted bodies enter this lookup. The digest narrows the search.
    internal long? EvidencePayload(string visit, string? body)
    {
        if (body == null || Encoding.UTF8.GetByteCount(body) < SharedEvidenceBytes)
            return null;
        string run =
            activities.GetRunByVisit(visit)
                ?? throw new InvalidDataException("Unknown evidence visit.");
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(body));
        return evidenceData.StoreEvidence(run, digest, body);
    }
    internal void RecordOccurrenceSemantics(string run, string visit, string type, object data)
    {
        JsonElement payload = JsonSerializer.SerializeToElement(
            Catalog.Secrets.Redact(
                JsonSerializer.SerializeToElement(
                    data,
                    JsonSerializerOptions.Web)),
            JsonSerializerOptions.Web);
        if (type == "inference.bound")
            activities.SetBinding(
                run,
                visit,
                payload.GetRawText());
        if (type == "block.routed" && payload.TryGetProperty("exit", out JsonElement outcome))
            activities.AddOutcome(
                run,
                visit,
                outcome.GetString());
        if (type is "operation.cancellation_settled" or "cancellation.requested")
            activities.SetProvenanceField(
                run,
                visit,
                type == "cancellation.requested"
                    ? "$.cancellationRequest"
                    : "$.cancellationSettlement",
                payload.GetRawText());
        if (type == "operation.continuation")
            activities.SetContinuation(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.recovering")
            activities.SetBehavior(
                run,
                visit,
                payload.GetRawText());
        if (type == "operation.unsuccessful_inputs")
            activities.RecordSemantics(
                run,
                visit,
                payload.GetRawText());
    }
}
