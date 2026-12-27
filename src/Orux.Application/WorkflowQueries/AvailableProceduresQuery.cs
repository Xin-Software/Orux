using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowQueries;

/// <summary>Requests available procedures data.</summary>
public sealed record AvailableProceduresQuery(string Run)
    : IQuery<object>;

internal sealed class AvailableProceduresHandler(
    ILedgerReader ledgerReader,
    ProcedureAuthority ledger)
    : ISyncQueryHandler<AvailableProceduresQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(AvailableProceduresQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            if (ledger.AuthorityFor(run) is not { } grant)
                return Result<object>.Success(Array.Empty<object>());
            int remaining = Math.Min(16384, Capacity.Current.RequestBytes / 8);
            List<object> choices = [];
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
            return Result<object>.Success(choices);
        }
    }
}
