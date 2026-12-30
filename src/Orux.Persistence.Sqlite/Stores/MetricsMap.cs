namespace Orux.Persistence.Sqlite;

[LedgerTable("Metrics")]
internal sealed partial class SqliteRunRecordStore
{
    public long CountRun(string run) =>
        db.Scalar<long>("SELECT count(*) FROM metrics WHERE run=@run", new { run });

    public List<MetricsProjection> Metrics(string run) =>
        db.Query<MetricsProjection>(
            """
            SELECT name,value,seq FROM metrics WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    public long NextMetricSequence(string run) =>
        db.Scalar<long>("SELECT COALESCE(MAX(seq),0)+1 FROM metrics WHERE run=@run", new { run });

    public void RecordMetric(string run, string name, double value, long seq) =>
        db.Execute(
            """
            INSERT INTO metrics(run, name, value, seq) VALUES(@run,@name,@value,@seq)
            """,
            new { run, name, value, seq });
}
