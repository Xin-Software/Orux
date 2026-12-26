using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerBlockState
{

    /// <summary>Starts an activity visit and returns its occurrence number.</summary>
    public int BeginVisit(string run, string visit, WorkflowRow row) =>
        writer.Commands.Send<BeginVisitCommand, int>(
            new BeginVisitCommand(run, visit, row)).Value;

    /// <summary>Records the input supplied to an activity visit.</summary>
    public void VisitInput(
        string visit,
        string field,
        string value) => _ = writer.Commands.Send<CaptureValueCommand, int>(
            new CaptureValueCommand(visit, "input", field, value, ResultCase: "success")).Value;

    /// <summary>Records an activity output for the selected port and result case.</summary>
    public void VisitOutput(
        string visit,
        string output,
        string port = "result",
        string resultCase = "success") => _ = writer.Commands.Send<CaptureValueCommand, int>(
            new CaptureValueCommand(visit, "output", port, output, resultCase)).Value;

    internal int WriteEvidence(
        string visit,
        string direction,
        string port,
        CapturedEvidence evidence,
        string resultCase)
    {
        long? payload = Records.EvidencePayload(visit, evidence.Body);
        return writer.Execution.OccurrenceEvidence.InsertWriteEvidence(
                   visit,
                   direction,
                   port,
                   evidence.Availability,
                   payload == null ? evidence.Body : null,
                   resultCase,
                   payload);
    }

    /// <inheritdoc/>
    public void RouteVisit(
        string run,
        string visit,
        WorkflowRow row,
        JsonElement output,
        WorkflowRoute[] routes)
    {
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            Catalog.Secrets,
            output);
        _ = writer.Commands.Send<RouteVisitCommand, int>(
            new RouteVisitCommand(run, visit, row, routes, evidence)).Value;
    }

    /// <summary>Gets captured input or output evidence for an activity visit.</summary>
    public ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port) =>
        writer.Queries.Get<EvidenceValueQuery, ValueEvidence>(
            new EvidenceValueQuery(owner, run, occurrence, direction, port)).Value;

    internal ValueEvidence ReadEvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port)
    {
        if (direction is not ("input" or "output") || port.Length is < 1 or > 128)
            throw new ApiError(
                422,
                "invalid_evidence_reference");
        lock (writer.Sync)
        {
            ActivityOccurrence observed = Records.Occurrence(owner, run, occurrence);
            JsonElement? contract = EvidenceContract(run, observed, direction, port);
            return writer.Execution.OccurrenceEvidence.EvidenceValue(
                       occurrence,
                       direction,
                       port,
                       run).Select(r => new ValueEvidence(
                           occurrence,
                           port,
                           direction,
                           r.Availability,
                           r.Value is null ? null : JsonSerializer.Deserialize<JsonElement>(
                               r.Value!),
                           r.ResultCase,
                           contract)).SingleOrDefault() ?? new(
                               occurrence,
                               port,
                               direction,
                               "unavailable",
                               null,
                               null,
                               contract);
        }
    }

    /// <summary>Expires captured evidence for a run owned by the caller.</summary>
    public void ExpireEvidence(string owner, string run) =>
        _ = writer.Commands.Send<ExpireEvidenceCommand, int>(
            new ExpireEvidenceCommand(owner, run)).Value;

    private JsonElement? EvidenceContract(
        string run,
        ActivityOccurrence observed,
        string direction,
        string port)
    {
        JsonElement? contract = null;
        WorkflowDesign? design = Catalog.DesignFor(BlockVersion(run));
        WorkflowRow? row = design?.Rows.SingleOrDefault(r => r.Id == observed.ActivityId);
        if (row != null)
        {
            var typed = new TypedWorkflow(design!, Catalog);
            if (direction == "output" && row.Routes.Any(
                r => r.Id == port) && port is not ("operational" or "failed"))
                contract = typed.Output(row, port).Document;
            else if (direction == "input" && port == "input")
                contract = typed.Input(
                    row)?.Document;
        }
        return contract;
    }
}
