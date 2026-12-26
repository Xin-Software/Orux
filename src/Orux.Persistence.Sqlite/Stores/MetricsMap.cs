namespace Orux.Persistence.Sqlite;

internal sealed class SqliteMetricsMap(SqliteWriteContext db) : MetricsMap
{

    internal override object? CountRun(string run) =>
        db.Scalar("SELECT count(*) FROM metrics WHERE run=@run", new { run });

    internal override List<MetricsRow> Metrics(string run) =>
        db.Query<MetricsRow>(
            """
            SELECT name,value,seq FROM metrics WHERE run=@run ORDER BY seq LIMIT 32
            """,
            new { run });

    internal override object? ReadRecordMetric(string run) =>
        db.Scalar("SELECT COALESCE(MAX(seq),0)+1 FROM metrics WHERE run=@run", new { run });

    internal override int InsertRecordMetric(string run, string name, double value, long seq) =>
        db.Execute(
            """
            INSERT INTO metrics(run, name, value, seq) VALUES(@run,@name,@value,@seq)
            """,
            new { run, name, value, seq });
}
