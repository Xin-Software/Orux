using System.Text.Json;
namespace Orux.Application.Workflows.Queries;

/// <summary>Reads evidence value.</summary>
public sealed record EvidenceValueQuery(
    string Owner,
    string Run,
    string Occurrence,
    string Direction,
    string Port) : IQuery<ValueEvidence>;

internal sealed class EvidenceValueHandler(
    IEvidenceReader evidenceData,
    IRunMetadataReader metadata,
    OccurrenceReader occurrences,
    Catalog Catalog)
    : ISyncQueryHandler<EvidenceValueQuery, ValueEvidence>
{
    /// <inheritdoc />
    public Result<ValueEvidence> Handle(
        EvidenceValueQuery request,
        CancellationToken cancellation) =>
        Result<ValueEvidence>.Success(ReadEvidenceValue(
            request.Owner,
            request.Run,
            request.Occurrence,
            request.Direction,
            request.Port));

    private ValueEvidence ReadEvidenceValue(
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
        ActivityOccurrence observed = occurrences.Read(new(owner, run, occurrence));
        JsonElement? contract = EvidenceContract(run, observed, direction, port);
        return evidenceData.EvidenceValue(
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

    private JsonElement? EvidenceContract(
        string run,
        ActivityOccurrence observed,
        string direction,
        string port)
    {
        JsonElement? contract = null;
        WorkflowDesign? design = Catalog.DesignFor(metadata.GetVersionById(run));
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
