using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class PromiseStore(SqliteWriteContext db)
{
    internal BrainPromisesMap BrainPromises { get; } = new(db);
    internal ForecastLinksMap ForecastLinks { get; } = new(db);
    internal ForecastIntentionsMap ForecastIntentions { get; } = new(db);

    private const string ForecastView = """
        CREATE TABLE IF NOT EXISTS forecast_links(
            id TEXT PRIMARY KEY REFERENCES brain_promises(id),call TEXT,child TEXT,
            rejected INTEGER NOT NULL DEFAULT 0,reported INTEGER
        );
        CREATE INDEX IF NOT EXISTS forecast_call ON forecast_links(call);
        CREATE TABLE IF NOT EXISTS forecast_intentions(
            id TEXT PRIMARY KEY REFERENCES brain_promises(id) ON DELETE CASCADE,
            digest TEXT NOT NULL,matched INTEGER
        );
        CREATE TEMP VIEW action_observations AS
        SELECT p.id,c.id AS call,json_extract(p.proposal,'$.action.key') AS task_key,
            f.child,coalesce(f.reported,x.exit_code) AS exit_code,f.reported,x.error,
            CASE t.matched WHEN 1 THEN 'same' WHEN 0 THEN 'different' END AS command_comparison,
            CASE
                WHEN f.child IS NOT NULL THEN r.state
                WHEN f.rejected THEN 'not_admitted'
                WHEN f.reported IS NOT NULL THEN 'completed'
                WHEN a.state='uncertain' AND x.call IS NULL THEN 'uncertain'
                WHEN f.call IS NULL THEN CASE
                    WHEN a.state IN ('completed','failed','cancelled') THEN 'not_admitted'
                    ELSE 'pending' END
                WHEN json_extract(p.proposal,'$.action.target')='effect' THEN 'unreported'
                WHEN x.call IS NULL THEN c.status
                WHEN json_extract(p.proposal,'$.action.key') IS NOT NULL THEN 'not_admitted'
                WHEN x.exit_code IS NULL THEN 'uncertain'
                ELSE 'completed'
            END AS state
        FROM brain_promises p
        JOIN forecast_links f ON f.id=p.id
        JOIN runs a ON a.id=p.source
        LEFT JOIN forecast_intentions t ON t.id=p.id
        LEFT JOIN local_calls c ON c.id=f.call AND c.run=p.source
        LEFT JOIN process_results x ON x.call=c.id
        LEFT JOIN runs r ON r.id=f.child;
        """;

    internal void Initialize() => db.Execute(
        """
        CREATE TABLE IF NOT EXISTS brain_promises(
            id TEXT PRIMARY KEY,thread TEXT NOT NULL,source TEXT NOT NULL,
            proposal TEXT NOT NULL,created TEXT NOT NULL,
            state TEXT NOT NULL DEFAULT 'open',delivery TEXT,closed TEXT,
            observation TEXT,observed TEXT,evaluation TEXT,evaluated TEXT
        );
        CREATE INDEX IF NOT EXISTS promise_source ON brain_promises(source);
        CREATE INDEX IF NOT EXISTS promise_pending ON brain_promises(observation)
            WHERE state!='released' AND observation IS NULL;
        """ + ForecastView);

    internal bool Insert(BrainReceipt source, string id, string proposal)
    {
        int inserted = BrainPromises.InsertPromise(
                           id,
                           source.ConversationId,
                           source.RunId,
                           proposal,
                           DateTimeOffset.UtcNow.ToString("O"));
        if (inserted == 0 && BrainPromises.ReadInsertPromise(
                                id,
                                proposal,
                                source.EventId) == null)
            throw new ApiError(409, "idempotency_conflict");
        return inserted != 0;
    }

    internal int BindForecast(string run, string? key, string? child, string? call = null) =>
        ForecastLinks.UpdateBindForecast(run, key, child, call);
}
