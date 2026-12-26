namespace Orux.Persistence.Sqlite;

internal sealed partial class ConversationAttention
{
    // Only the scheduler owns a hold. A model may legitimately use any reason as a checkpoint.
    internal void InitializeStimulusState()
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

    // Yielding preserves admission until the cumulative active lease ends. Keep charge history
    // intact and let the scheduler renew the lease at the next affordable activation.
    internal void CheckOperatingLease(string run)
    {
        if (Limits.Weekly is not { Operating: true })
            return;
        writer.Usage.OperatingAdmissions.UpdateCheckOperatingLease(run, Limits.RunAgeSeconds);
    }
}
