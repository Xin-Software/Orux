using System.Text.Json;
using Orux.Application;
using Orux.Contracts;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteRunReader(SqliteWriteContext db)
    : IRunReader, IRunDispatchReader
{
    private const string Details = """
        SELECT id,workflow,version,state,created,result,session,fingerprint,
            (SELECT value FROM block_values WHERE run=runs.id AND name='reply.outcome'
                AND runs.state='completed') AS Outcome,
            coalesce(run_reason, (SELECT 'operating_allowance_exhausted' FROM operating_holds
                WHERE root=runs.id AND released IS NULL AND runs.state='queued')) AS Reason
        FROM runs WHERE owner=@owner
        """;

    /// <inheritdoc />
    public Run? Get(string owner, string id)
    {
        lock (db.Sync)
        {
            Row? row = db.Query<Row>(Details + " AND id=@id", new { owner, id }).SingleOrDefault();
            return row == null ? null : Project(row, db.Session.CheckoutRequests.Status(id));
        }
    }

    /// <inheritdoc />
    public PriorSubmission? Prior(string owner, string key)
    {
        lock (db.Sync)
        {
            Row? row = db.Query<Row>(Details + " AND key=@key", new { owner, key })
                .SingleOrDefault();
            return row == null ? null : new(
                row.Fingerprint, Project(row, db.Session.CheckoutRequests.Status(row.Id)));
        }
    }

    /// <inheritdoc />
    public List<Run> List(string owner)
    {
        lock (db.Sync)
        {
            return db.Query<Row>(
                """
                SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                    block_values WHERE run=runs.id AND name='reply.outcome' AND
                    runs.state='completed') AS Outcome,omitted FROM (
                    SELECT id,workflow,version,state,created,session,
                        CASE WHEN octet_length(result) <= 65536 THEN result END AS result,
                        coalesce(octet_length(result) > 65536,0) AS omitted
                    FROM runs WHERE owner=@owner ORDER BY created DESC LIMIT 100
                ) AS runs ORDER BY created DESC
                """,
                new { owner }).ConvertAll(row => Project(row, null));
        }
    }

    private static Run Project(Row row, CheckoutStatus? checkout) => new(
        row.Id,
        row.Workflow,
        row.Version,
        row.State,
        row.Created,
        row.Result == null ? null : JsonSerializer.Deserialize<JsonElement>(row.Result),
        row.Session)
    {
        Checkout = checkout,
        Reason = row.Reason,
        Outcome = row.Outcome,
        ResultOmitted = row.Omitted,
    };

    private sealed class Row
    {
        public string Id { get; init; } = null!;
        public string Workflow { get; init; } = null!;
        public string Version { get; init; } = null!;
        public string State { get; init; } = null!;
        public string Created { get; init; } = null!;
        public string? Result { get; init; }
        public string? Session { get; init; }
        public string? Outcome { get; init; }
        public string? Reason { get; init; }
        public string Fingerprint { get; init; } = null!;
        public bool Omitted { get; init; }
        public string Prompt { get; init; } = null!;
        public string ExternalId { get; init; } = null!;
        public string ExternalRevision { get; init; } = null!;
        public int ExternalPolls { get; init; }
    }
}
