using System.Text.Json.Serialization;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests available procedures data.</summary>
public sealed record AvailableProceduresQuery(string Run)
    : IQuery<List<ProcedureOffer>>;

internal sealed class AvailableProceduresHandler(
    ProcedureAuthorityReader ledger)
    : ISyncQueryHandler<AvailableProceduresQuery, List<ProcedureOffer>>
{
    /// <inheritdoc />
    public Result<List<ProcedureOffer>> Handle(
        AvailableProceduresQuery message,
        CancellationToken cancellation)
    {
        string run = message.Run;
        if (ledger.AuthorityFor(run) is not { } grant)
            return Result<List<ProcedureOffer>>.Success([]);
        int remaining = Math.Min(16384, Capacity.Current.RequestBytes / 8);
        List<ProcedureOffer> choices = [];
        foreach (GrantScope scope in grant.Scopes)
        {
            if (ledger.Offer(scope) is not { } option)
                continue;
            int bytes = JsonSerializer.SerializeToUtf8Bytes(option).Length;
            if (bytes > remaining)
                continue;
            remaining -= bytes;
            choices.Add(option);
        }
        return Result<List<ProcedureOffer>>.Success(choices);
    }
}

/// <summary>Describes the permitted creation or revision of a workflow.</summary>
public sealed record ProcedureOffer(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("create")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? Create = null,
    [property: JsonPropertyName("published")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Published = null,
    [property: JsonPropertyName("revision")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    long? Revision = null,
    [property: JsonPropertyName("dataVersion")] int DataVersion = 2,
    [property: JsonPropertyName("design")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    JsonElement? Design = null);
