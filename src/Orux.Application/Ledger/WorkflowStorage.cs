using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerBlockState
{
    /// <summary>Starts an activity visit and returns its occurrence number.</summary>
    public int BeginVisit(string run, string visit, WorkflowRow row) =>
        writer.Commands.Send<BeginVisitCommand, int>(
            new BeginVisitCommand(run, visit, row)).Require();

    /// <summary>Records the input supplied to an activity visit.</summary>
    public void VisitInput(
        string visit,
        string field,
        string value) => _ = writer.Commands.Send<CaptureValueCommand, int>(
            new CaptureValueCommand(visit, "input", field, value, ResultCase: "success")).Require();

    /// <summary>Records an activity output for the selected port and result case.</summary>
    public void VisitOutput(
        string visit,
        string output,
        string port = "result",
        string resultCase = "success") => _ = writer.Commands.Send<CaptureValueCommand, int>(
            new CaptureValueCommand(visit, "output", port, output, resultCase)).Require();

    internal int WriteEvidence(
        string visit,
        string direction,
        string port,
        CapturedEvidence evidence,
        string resultCase)
    {
        long? payload = Records.EvidencePayload(visit, evidence.Body);
        return writer.Execution.WriteEvidence(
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
            new RouteVisitCommand(run, visit, row, routes, evidence)).Require();
    }

    /// <summary>Gets captured input or output evidence for an activity visit.</summary>
    public ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port) =>
        writer.Queries.Get<EvidenceValueQuery, ValueEvidence>(
            new EvidenceValueQuery(owner, run, occurrence, direction, port)).Require();

    /// <summary>Expires captured evidence for a run owned by the caller.</summary>
    public void ExpireEvidence(string owner, string run) =>
        _ = writer.Commands.Send<ExpireEvidenceCommand, int>(
            new ExpireEvidenceCommand(owner, run)).Require();
}
