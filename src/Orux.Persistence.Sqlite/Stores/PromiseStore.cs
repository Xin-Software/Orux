namespace Orux.Persistence.Sqlite;

internal sealed class PromiseStore(SqliteWriteContext db)
{
    internal BrainPromisesMap BrainPromises { get; } = new(db);
    internal ForecastLinksMap ForecastLinks { get; } = new(db);
    internal ForecastIntentionsMap ForecastIntentions { get; } = new(db);
}
