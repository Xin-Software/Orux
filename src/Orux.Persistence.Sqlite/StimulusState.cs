namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // Only the scheduler owns a hold. A model may legitimately use any reason as a checkpoint.
    private void InitializeStimulusState()
    {
        if (writer.Scalar(
            "SELECT 1 FROM pragma_table_info('brain_inbox') WHERE name='operating_held'"
        ) == null)
            writer.Write(
                () => writer.Exec(
                    """
                    ALTER TABLE brain_inbox ADD COLUMN operating_held INTEGER NOT NULL DEFAULT 0;
                    UPDATE brain_inbox SET reason=NULL
                    WHERE state='queued' AND attempts=0 AND reason='operating_allowance_exhausted';
                    UPDATE discovery_items SET state='staged'
                    WHERE reason='interest' AND parent IS NULL AND attempts=0
                        AND state IN ('pending','backlog','done') AND interest IS NOT NULL
                        AND EXISTS(SELECT 1 FROM brain_inbox WHERE event=origin
                            AND state IN ('queued','running','deferred'));
                    UPDATE discovery_items SET state='discarded',interest=NULL
                    WHERE reason='interest' AND parent IS NULL AND attempts=0
                        AND state IN ('pending','backlog','done')
                        AND EXISTS(SELECT 1 FROM brain_inbox WHERE event=origin
                            AND state IN ('failed','uncertain','ignored'));
                    """
                )
            );
        writer.Exec(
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
            """
        );
    }

    // Yielding preserves admission until the cumulative active lease ends. Keep charge history
    // intact and let the scheduler renew the lease at the next affordable activation.
    internal void CheckOperatingLease(string run)
    {
        if (Limits.Weekly is not { Operating: true })
            return;
        writer.Exec(
            """
            WITH lease AS MATERIALIZED (
                SELECT a.root,max(0,unixepoch(r.updated,'subsec')
                    -unixepoch(r.created,'subsec')) AS seconds
                FROM active_admissions a JOIN runs r ON r.id=a.root
                WHERE a.stimulus=(SELECT stimulus FROM active_admissions WHERE root=$0)
            )
            INSERT INTO completed_leases SELECT root FROM lease
            WHERE (SELECT sum(seconds) FROM lease)>=$1
            """,
            run,
            Limits.RunAgeSeconds
        );
    }
}
