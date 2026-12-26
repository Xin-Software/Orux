namespace Orux.Persistence.Sqlite;

internal sealed class ActivityChargesMap(SqliteWriteContext db)
{
    internal object? ReadTreeActivityCharges(string ancestor) =>
        db.Scalar(
            """
            SELECT COALESCE(sum(activations),0) FROM activity_charges WHERE run IN
            (SELECT child FROM run_lineage WHERE ancestor=@ancestor)
            """,
            new { ancestor });

    internal int InsertChargeActivation(string run) =>
        db.Execute(
            """
            INSERT INTO activity_charges(run, activations) VALUES(@run,1) ON CONFLICT(run) DO
                UPDATE SET activations=activations+1
            """,
            new { run });
}
