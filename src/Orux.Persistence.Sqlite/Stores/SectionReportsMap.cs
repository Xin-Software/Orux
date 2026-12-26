namespace Orux.Persistence.Sqlite;

internal sealed class SectionReportsMap(SqliteWriteContext db)
{
    internal int InsertRecordWindow(string attempt, string? report) =>
        db.Execute(
            """
            INSERT INTO section_reports(attempt, report) VALUES(@attempt,@report)
            """,
            new { attempt, report });
}
