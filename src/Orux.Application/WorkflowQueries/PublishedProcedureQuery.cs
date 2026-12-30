using static Orux.Application.WorkflowExecution.ProcedureAuthority;
using Orux.Core;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests published procedure data.</summary>
public sealed record PublishedProcedureQuery(
    string Run,
    string Proposal)
    : IQuery<bool>;

internal sealed class PublishedProcedureHandler(
    IWorkflowReader workflowReader,
    ProcedureAuthorityReader ledger)
    : ISyncQueryHandler<PublishedProcedureQuery, bool>
{
    /// <inheritdoc />
    public Result<bool> Handle(PublishedProcedureQuery message, CancellationToken cancellation)
    {
        if (!ledger.ProcedureCommitted(message.Run))
            return Result<bool>.Success(false);
        if (workflowReader.GetFingerprintByRun(message.Run)
            != Fingerprint(message.Proposal))
            throw new ApiError(409, "decision_conflict");
        return Result<bool>.Success(true);
    }
}
