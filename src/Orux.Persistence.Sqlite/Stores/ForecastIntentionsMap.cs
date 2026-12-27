namespace Orux.Persistence.Sqlite;

[LedgerTable("ForecastIntentions")]
internal sealed partial class SqlitePromiseStore
{
    public object? GetDigestById(string id) =>
        db.Scalar("SELECT digest FROM forecast_intentions WHERE id=@id", new { id });

    public int InsertRecordIntention(string id, string digest) =>
        db.Execute(
            "INSERT INTO forecast_intentions(id,digest) VALUES(@id,@digest)",
            new { id, digest });

    public int UpdateBeginCommand(string call, string digest) =>
        db.Execute(
            """
            UPDATE forecast_intentions SET matched=(digest=@digest)
            WHERE id IN (SELECT id FROM forecast_links WHERE call=@call) AND matched IS NULL
            """,
            new { call, digest });
}
