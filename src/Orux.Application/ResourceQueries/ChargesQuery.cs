namespace Orux.Application.ResourceQueries;

/// <summary>Requests charges data.</summary>
public sealed record ChargesQuery(string? Cursor)
    : IQuery<object>;

internal sealed class ChargesHandler(
    IUsageReader usageReader,
    ILedgerReader ledgerReader)
    : ISyncQueryHandler<ChargesQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(ChargesQuery message, CancellationToken cancellation)
    {
        string? cursor = message.Cursor;
        lock (ledgerReader.Sync)
        {
            var rows = usageReader.Charges(cursor).Select(row => new
            {
                attempt = row.Id,
                stimulus = row.Stimulus,
                periodOperatingTokens = row.Tokens,
                periodOperatingGbp = row.GbpNano / 1000000000m,
                run = row.Run,
                provider = row.Provider,
                model = row.Model,
                period = DateTimeOffset.FromUnixTimeSeconds(row.Period),
                priceVersion = row.Price,
                inputPerMillion = row.Price is null ? null : row.Ri / (decimal?)1000,
                outputPerMillion = row.Price is null ? null : row.Ro / (decimal?)1000,
                inputBound = row.InputCap,
                outputBound = row.OutputCap,
                input = row.Input,
                output = row.Output,
                state = row.BillingState,
                verifiedInput = row.VerifiedInput,
                verifiedOutput = row.VerifiedOutput,
            }).ToList();
            return Result<object>.Success(new
            {
                items = rows.Take(32).ToArray(),
                cursor = rows.Count == 33 ? rows[31].attempt : null,
            });
        }
    }
}
