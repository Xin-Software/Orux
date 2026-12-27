namespace Orux.Persistence.Sqlite;

[LedgerTable("Metrics")]
internal sealed partial class SqliteExecutionStore
{
    public object? CountRun(string run) =>
        db.Scalar("SELECT count(*) FROM metrics WHERE run=@run", new { run });

    public List<MetricsProjection> Metrics(string run) =>
        db.Query<MetricsProjection>(
            """
            SELECT name,value,seq FROM metrics WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    public object? ReadRecordMetric(string run) =>
        db.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM metrics WHERE run=@run", new { run });

    public int InsertRecordMetric(string run, string name, double value, long seq) =>
        db.Execute(
            """
            INSERT INTO metrics(run, name, value, seq) VALUES(@run,@name,@value,@seq)
            """,
            new { run, name, value, seq });
}
