namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Cursor uses the admission sequence, including across period boundaries.
    internal object Charges(string? cursor)
    {
        lock (writer.Sync)
        {
            var rows = writer.Rows(
                """
                SELECT a.id,a.run,a.provider,a.model,w.period,w.price,w.ri,w.ro,
                    a.input_cap,a.output_cap,a.input,a.output,v.billing_state,
                    w.verified_input,w.verified_output,o.stimulus,p.tokens,p.gbp_nano
                FROM attempts a JOIN weekly_charges w ON w.attempt=a.id
                JOIN weekly_attempts v ON v.id=a.id
                LEFT JOIN invocations i ON i.child=a.run
                LEFT JOIN operating_admissions o ON o.root=coalesce(i.root,a.run)
                LEFT JOIN operating_periods p ON p.period=w.period
                WHERE $0 IS NULL OR a.rowid<(SELECT rowid FROM attempts WHERE id=$0)
                ORDER BY a.rowid DESC LIMIT 33
                """,
                row => new
                {
                    attempt = row.GetString(0),
                    stimulus = Text(row, 15),
                    periodOperatingTokens = Integer(row, 16),
                    periodOperatingGbp = Integer(row, 17) / 1000000000m,
                    run = row.GetString(1),
                    provider = Text(row, 2),
                    model = Text(row, 3),
                    period = DateTimeOffset.FromUnixTimeSeconds(row.GetInt64(4)),
                    priceVersion = Text(row, 5),
                    inputPerMillion = row.IsDBNull(5) ? null : row.GetInt64(6) / (decimal?)1000,
                    outputPerMillion = row.IsDBNull(5) ? null : row.GetInt64(7) / (decimal?)1000,
                    inputBound = row.GetInt64(8),
                    outputBound = row.GetInt64(9),
                    input = Integer(row, 10),
                    output = Integer(row, 11),
                    state = row.GetString(12),
                    verifiedInput = Integer(row, 13),
                    verifiedOutput = Integer(row, 14),
                },
                cursor
            );
            return new
            {
                items = rows.Take(32).ToArray(),
                cursor = rows.Count == 33 ? rows[31].attempt : null,
            };
        }
    }
}
