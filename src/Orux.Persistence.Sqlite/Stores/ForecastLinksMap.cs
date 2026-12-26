namespace Orux.Persistence.Sqlite;

internal sealed class SqliteForecastLinksMap(SqliteWriteContext db) : ForecastLinksMap
{
    internal override int InsertForecast(string id, string? call) =>
        db.Execute(
            "INSERT OR IGNORE INTO forecast_links(id,call) VALUES(@id,@call)",
            new { id, call });

    internal override int UpdateBindForecast(
        string run,
        string? key,
        string? child,
        string? call) =>
        db.Execute(
            """
            UPDATE forecast_links SET child=@child,call=@call,rejected=@child IS NULL
            WHERE child IS NULL AND rejected=0 AND (call IS NULL OR call=@call)
            AND id IN (SELECT id FROM brain_promises WHERE source=@run AND state='open'
                AND json_extract(proposal,'$.action.target')='delegate'
                AND json_extract(proposal,'$.action.key') IS @key)
            """,
            new { run, key, child, call });

    internal override int UpdateObserveEffect(string id, string call, string run, long code) =>
        db.Execute(
            """
            UPDATE forecast_links SET reported=@code WHERE id=@id AND call=@call
              AND (reported IS NULL OR reported=@code)
              AND id IN (SELECT id FROM brain_promises WHERE source=@run AND state!='released'
                AND json_extract(proposal,'$.action.target')='effect')
            """,
            new { id, call, run, code });

    internal override int UpdateSelectForecastCall(string run, string call) =>
        db.Execute(
            """
            UPDATE forecast_links SET call=@call WHERE call IS NULL AND id IN (
                SELECT id FROM brain_promises WHERE source=@run AND state='open'
                AND json_extract(proposal,'$.action.target') IN ('shell','effect')
            )
            """,
            new { run, call });
}
