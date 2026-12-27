namespace Orux.Persistence.Sqlite;

internal sealed partial class SchemaInitialization
{
    private void InitializeBrain()
    {
        InitializePromiseStore();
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
        InitializeDiscovery();
        InitializeStimulusState();
        InitializeTasks();
    }

    private void InitializeAttention()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS attention_limits(
                id INTEGER PRIMARY KEY CHECK(id=1),contexts INTEGER,bytes INTEGER
            );
            INSERT OR IGNORE INTO attention_limits VALUES(1,0,1048576);
            CREATE TABLE IF NOT EXISTS dialogue_turns(
                seq INTEGER PRIMARY KEY,event TEXT UNIQUE REFERENCES brain_inbox(event),
                thread TEXT NOT NULL,route TEXT,position INTEGER
            );
            CREATE INDEX IF NOT EXISTS dialogue_order ON dialogue_turns(thread,route,seq);
            CREATE TABLE IF NOT EXISTS dialogue_exclusions(event TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS focus_routes(
                thread TEXT PRIMARY KEY,focus TEXT,objective TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_pins(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,objective TEXT,
                selected_run TEXT,routed INTEGER DEFAULT 0,archived INTEGER DEFAULT 0,
                evaluated INTEGER DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS followup_subjects(
                work TEXT PRIMARY KEY,source TEXT NOT NULL REFERENCES brain_origins(run),
                focus TEXT,objective TEXT,archived INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS subject_active ON followup_subjects(focus)
                WHERE archived=0;
            CREATE TABLE IF NOT EXISTS working_memory(
                id TEXT PRIMARY KEY,objective TEXT,revision INTEGER,level TEXT,
                visits INTEGER,last_use TEXT,activity INTEGER,cue TEXT
            );
            CREATE TABLE IF NOT EXISTS focus_episodes(
                event TEXT PRIMARY KEY REFERENCES brain_inbox(event),focus TEXT,seq INTEGER,
                detail INTEGER,processed INTEGER DEFAULT 0,accessed TEXT,
                archived INTEGER DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS episode_focus ON focus_episodes(focus,seq);
            CREATE VIEW IF NOT EXISTS focus_usage AS
                SELECT id,objective,revision,level,cue,visits,last_use,activity,
                    coalesce((SELECT sum(detail) FROM focus_episodes WHERE focus=id),0)
                    +octet_length(cue)+octet_length(objective) AS size FROM working_memory;
            """);
        writer.Execute(
            $$"""
            CREATE UNIQUE INDEX IF NOT EXISTS episode_order ON focus_episodes(seq);
            CREATE TEMP VIEW pending_obligations AS
                SELECT p.rowid AS seq,p.id,p.thread,p.proposal,o.event,
                    CASE WHEN s.work IS NULL THEN e.focus
                        WHEN s.archived=0 THEN s.focus END AS focus
                FROM brain_promises p JOIN brain_origins o ON o.run=p.source
                LEFT JOIN followup_subjects s ON s.work='{{Orux
                    .Application.Persistence.SubjectKeys.ReviewPrefix}}'||p.id
                LEFT JOIN focus_episodes e ON e.event=o.event AND e.archived=0
                WHERE p.state IN ('open','queued');
            """);
    }

    private void InitializeStimulusState()
    {
        writer.Execute(
            """
            CREATE TRIGGER IF NOT EXISTS settle_interest AFTER UPDATE OF state ON brain_inbox
            WHEN NEW.state IN ('handled','failed','uncertain','ignored') BEGIN
                UPDATE discovery_items SET state=CASE
                    WHEN NEW.state!='handled' THEN 'discarded'
                    WHEN json_extract(interest,'$.priority')='dormant' THEN 'done'
                    ELSE 'pending' END,
                    interest=CASE WHEN NEW.state='handled' THEN interest END
                WHERE origin=NEW.event AND parent IS NULL AND state='staged';
            END;
            CREATE INDEX IF NOT EXISTS interest_key ON discovery_items(
                json_extract(interest,'$.opportunity')) WHERE reason='interest';
            CREATE TRIGGER IF NOT EXISTS reassess_interest AFTER UPDATE OF state ON discovery_items
            WHEN OLD.state='staged' AND NEW.state IN ('pending','done')
                AND json_extract(NEW.interest,'$.opportunity') IS NOT NULL BEGIN
                UPDATE discovery_items SET state='done',detail='superseded_assessment'
                WHERE reason='interest' AND state IN ('pending','backlog') AND attempts=0
                    AND json_extract(interest,'$.opportunity')=
                        json_extract(NEW.interest,'$.opportunity')
                    AND rowid < (SELECT max(rowid) FROM discovery_items
                        WHERE reason='interest' AND state IN ('pending','backlog','running','done')
                        AND json_extract(interest,'$.opportunity')=
                            json_extract(NEW.interest,'$.opportunity'));
            END;
            """);
    }

    private void InitializeDiscovery() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS opportunity_cues(
            origin TEXT PRIMARY KEY,reason TEXT NOT NULL,presented TEXT,seen INTEGER DEFAULT 0);
        CREATE INDEX IF NOT EXISTS cue_visibility ON opportunity_cues(seen);
        CREATE TABLE IF NOT EXISTS discovery_config(
            singleton INTEGER PRIMARY KEY CHECK(singleton=1), revision TEXT NOT NULL,
            paused INTEGER NOT NULL, hourly INTEGER NOT NULL, overflow INTEGER DEFAULT 0,
            intake TEXT DEFAULT 'automatic'
        );
        CREATE TABLE IF NOT EXISTS discovery_items(
            id TEXT PRIMARY KEY,origin TEXT NOT NULL,reason TEXT NOT NULL,subject TEXT,
            reference TEXT,revision INTEGER,parent TEXT,interest TEXT,
            created INTEGER NOT NULL,due INTEGER NOT NULL,state TEXT NOT NULL DEFAULT 'pending',
            run TEXT,attempts INTEGER NOT NULL DEFAULT 0,detail TEXT,
            step INTEGER NOT NULL DEFAULT 0,failures INTEGER NOT NULL DEFAULT 0,checkpoint TEXT,
            UNIQUE(origin,reason,reference,revision)
        );
        CREATE INDEX IF NOT EXISTS discovery_due ON discovery_items(state,due);
        CREATE UNIQUE INDEX IF NOT EXISTS experiment_reference ON discovery_items(reference)
            WHERE reason='prediction';
        CREATE TRIGGER IF NOT EXISTS experiment_status AFTER UPDATE OF state ON discovery_items
        WHEN NEW.reason='prediction' AND NEW.state!='done' BEGIN
            UPDATE brain_inbox SET state=CASE WHEN NEW.state IN ('failed','uncertain','discarded')
                THEN NEW.state ELSE 'background' END
            WHERE event=NEW.reference AND state!='ignored';
        END;
        CREATE TRIGGER IF NOT EXISTS discovery_abandon AFTER UPDATE OF state ON discovery_items
        WHEN NEW.state IN ('discarded','expired','failed','uncertain') BEGIN
            UPDATE discovery_items SET state='discarded',interest=NULL
            WHERE state='staged' AND parent=NEW.id;
        END;
        CREATE TABLE IF NOT EXISTS discovery_cues(
            item TEXT NOT NULL,origin TEXT NOT NULL,reason TEXT NOT NULL,
            PRIMARY KEY(item,origin)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS discovery_members(
            event TEXT PRIMARY KEY REFERENCES focus_episodes(event),item TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS opportunity_members ON discovery_members(item);
        CREATE TABLE IF NOT EXISTS discovery_presented(
            run TEXT,item TEXT,PRIMARY KEY(run,item)
        ) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS discovery_signals(
            item TEXT PRIMARY KEY,document TEXT,revision INTEGER,relevance TEXT,seen TEXT
        );
        CREATE UNIQUE INDEX IF NOT EXISTS signal_once ON discovery_signals(document,revision);
        """);

    private void InitializeTasks() => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS task_events(
            event TEXT PRIMARY KEY REFERENCES brain_inbox(event),task TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS task_members ON task_events(task);
        CREATE TABLE IF NOT EXISTS task_updates(
            seq INTEGER PRIMARY KEY,task TEXT NOT NULL,event TEXT NOT NULL,
            run TEXT NOT NULL,record TEXT NOT NULL,created INTEGER NOT NULL,
            UNIQUE(run,record));
        CREATE INDEX IF NOT EXISTS task_history ON task_updates(task,seq);
        """);
}
