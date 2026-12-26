namespace Orux.Persistence.Sqlite;

internal sealed class SqliteForecastIntentionsMap(SqliteWriteContext db) : ForecastIntentionsMap
{
    internal override object? GetDigestById(string id) =>
        db.Scalar("SELECT digest FROM forecast_intentions WHERE id=@id", new { id });

    internal override int InsertRecordIntention(string id, string digest) =>
        db.Execute(
            "INSERT INTO forecast_intentions(id,digest) VALUES(@id,@digest)",
            new { id, digest });

    internal override int UpdateBeginCommand(string call, string digest) =>
        db.Execute(
            """
            UPDATE forecast_intentions SET matched=(digest=@digest)
            WHERE id IN (SELECT id FROM forecast_links WHERE call=@call) AND matched IS NULL
            """,
            new { call, digest });
}
