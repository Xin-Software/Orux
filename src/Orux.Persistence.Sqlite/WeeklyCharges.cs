namespace Orux.Persistence.Sqlite;

internal sealed partial class BudgetQueries
{
    // Cursor uses the admission sequence, including across period boundaries.
    internal object Charges(string? cursor)
    {
        lock (writer.Sync)
        {
            var rows = writer.Usage.Attempts.Charges(cursor).Select(row => new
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
            return new
            {
                items = rows.Take(32).ToArray(),
                cursor = rows.Count == 33 ? rows[31].attempt : null,
            };
        }
    }
}
