namespace Orux.Persistence.Sqlite;

internal sealed class OperatingAdmissionsMap(SqliteWriteContext db)
{
    internal long? HasRoot(string root) =>
        db.Scalar<long?>("SELECT 1 FROM operating_admissions WHERE root=@root", new { root });

    internal long? ReadAdmitted(string stimulus) =>
        db.Scalar<long?>(
            "SELECT 1 FROM active_admissions WHERE stimulus=@stimulus LIMIT 1",
            new { stimulus });

    internal int InsertAdmitOperating(string root, string stimulus, long period) =>
        db.Execute(
            """
            INSERT INTO operating_admissions(root, stimulus, period) VALUES(@root,@stimulus,
                @period)
            """,
            new { root, stimulus, period });
}
