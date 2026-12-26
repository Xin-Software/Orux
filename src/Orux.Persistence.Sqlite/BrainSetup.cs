using Orux.Core;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainSetup(
    SqliteWriteContext writer,
    AttentionCommands Attention,
    DiscoveryCommands Discovery,
    EffortQueries Effort)
{
    internal void InitializeBrain()
    {
        writer.Promise.Initialize();
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS workflow_subscriptions(
                run TEXT REFERENCES runs(id),thread TEXT NOT NULL,PRIMARY KEY(run,thread)
            );
            CREATE TABLE IF NOT EXISTS brain_install(id INTEGER PRIMARY KEY CHECK(id=1));
            CREATE TABLE IF NOT EXISTS brain_config(
                id INTEGER PRIMARY KEY CHECK(id=1),document TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS brain_permits(
                brain TEXT,workflow TEXT,version TEXT,environment TEXT,
                revision TEXT,expires INTEGER,
                PRIMARY KEY(brain,workflow,version)
            );
            CREATE TABLE IF NOT EXISTS brain_inbox(
                seq INTEGER PRIMARY KEY,event TEXT UNIQUE NOT NULL,thread TEXT NOT NULL,
                message TEXT NOT NULL,remember INTEGER NOT NULL,created TEXT NOT NULL,
                state TEXT NOT NULL DEFAULT 'queued',run TEXT UNIQUE REFERENCES runs(id),
                reply TEXT,reason TEXT,attempts INTEGER NOT NULL DEFAULT 0,
                sources TEXT NOT NULL DEFAULT '[]',wake TEXT,
                operating_held INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS brain_origins(
                run TEXT PRIMARY KEY REFERENCES runs(id),
                event TEXT NOT NULL REFERENCES brain_inbox(event),
                decision TEXT,discovery_item TEXT
            );
            CREATE INDEX IF NOT EXISTS discovery_attempts ON brain_origins(discovery_item)
                WHERE discovery_item IS NOT NULL;
            CREATE INDEX IF NOT EXISTS origin_event ON brain_origins(event);
            CREATE INDEX IF NOT EXISTS brain_due ON brain_inbox(state,wake);
            CREATE INDEX IF NOT EXISTS brain_ready ON brain_inbox(state,seq);
            CREATE INDEX IF NOT EXISTS brain_thread ON brain_inbox(thread,seq);
            """);
        Discovery.InitializeDiscovery();
        Attention.InitializeStimulusState();
        Effort.InitializeTasks();
    }
}
