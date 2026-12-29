using Orux.Core;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests procedure grant data.</summary>
public sealed record ProcedureGrantQuery(
    string Run,
    string Id,
    bool Create)
    : IQuery<string>;

internal sealed class ProcedureGrantHandler(
    ProcedureGrantReader reader) : ISyncQueryHandler<ProcedureGrantQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(ProcedureGrantQuery query, CancellationToken cancellation) =>
        Result<string>.Success(reader.Read(query));
}

internal sealed class ProcedureGrantReader(
    IProcedureAuthorityProjection ledger)
{
    internal string Read(ProcedureGrantQuery message)
    {
        return ledger.ApprovedGrant(
            message.Run,
            message.Id,
            message.Create) ?? throw new ApiError(403, "forbidden");
    }
}
