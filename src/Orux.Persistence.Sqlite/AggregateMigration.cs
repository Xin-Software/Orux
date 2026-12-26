namespace Orux.Persistence.Sqlite;

public sealed partial class SqliteDatabase
{
    // Upgrade both schema versions in one transaction, including evidence for version 11.
    private void UpgradeAggregates(int schema) => writer.Write(
        () =>
        {
            if (writer.Scalar(
                "SELECT 1 FROM pragma_table_info('sessions') WHERE name='is_brain'") == null)
            {
                // Several early extension tables did not enforce the parent key.
                if (writer.Scalar(
                    """
                    SELECT 1 FROM (
                        SELECT attempt FROM section_reports UNION ALL
                        SELECT attempt FROM prompt_changes UNION ALL
                        SELECT attempt FROM cache_writes UNION ALL
                        SELECT attempt FROM usage_detail
                    ) x WHERE NOT EXISTS(SELECT 1 FROM attempts a WHERE a.id=x.attempt)
                    LIMIT 1
                    """) != null)
                    throw new InvalidDataException("Missing attempt during ledger upgrade.");
                // A partial activation cannot be safely folded into a missing parent.
                if (writer.Scalar(
                    """
                    SELECT 1 FROM (
                        SELECT run FROM brain_decisions UNION ALL SELECT run FROM discovery_runs
                    ) x WHERE NOT EXISTS(SELECT 1 FROM brain_origins b WHERE b.run=x.run)
                    LIMIT 1
                    """) != null)
                    throw new InvalidDataException("Missing activation during ledger upgrade.");
                writer.Execute(
                    """
                    ALTER TABLE brain_origins ADD COLUMN decision TEXT;
                    ALTER TABLE brain_origins ADD COLUMN discovery_item TEXT;
                    UPDATE brain_origins SET
                        decision=(SELECT decision FROM brain_decisions d WHERE
                            d.run=brain_origins.run),
                        discovery_item=(SELECT item FROM discovery_runs d WHERE
                            d.run=brain_origins.run);
                    DROP TABLE discovery_runs;
                    DROP TABLE brain_decisions;
                    ALTER TABLE local_calls ADD COLUMN command_digest TEXT;
                    UPDATE local_calls SET command_digest=(
                        SELECT digest FROM command_digests WHERE call=local_calls.id);
                    DROP TABLE command_digests;
                    ALTER TABLE operating_admissions ADD COLUMN completed INTEGER NOT NULL
                        DEFAULT 0;
                    UPDATE operating_admissions SET completed=1 WHERE root IN (
                        SELECT root FROM completed_leases);
                    DROP VIEW active_admissions;
                    CREATE VIEW active_admissions AS
                        SELECT root,stimulus,period FROM operating_admissions WHERE completed=0;
                    DROP TABLE completed_leases;
                    ALTER TABLE sessions ADD COLUMN title TEXT;
                    ALTER TABLE sessions ADD COLUMN archived INTEGER;
                    ALTER TABLE sessions ADD COLUMN workspace TEXT;
                    ALTER TABLE sessions ADD COLUMN workspace_revision TEXT;
                    ALTER TABLE sessions ADD COLUMN environment TEXT;
                    ALTER TABLE sessions ADD COLUMN environment_revision TEXT;
                    ALTER TABLE sessions ADD COLUMN draft_version TEXT;
                    ALTER TABLE sessions ADD COLUMN is_brain INTEGER NOT NULL DEFAULT 0;
                    UPDATE sessions AS s SET
                        title=(SELECT x.title FROM session_labels x WHERE x.session=s.id),
                        archived=(SELECT x.archived FROM session_labels x WHERE x.session=s.id),
                        workspace=(SELECT x.workspace FROM session_workspaces x WHERE
                            x.session=s.id),
                        workspace_revision=(SELECT x.revision FROM session_workspaces x WHERE
                            x.session=s.id),
                        environment=(SELECT x.environment FROM session_environments x WHERE
                            x.session=s.id),
                        environment_revision=(SELECT x.revision FROM session_environments x
                            WHERE x.session=s.id),
                        draft_version=(SELECT x.version FROM draft_sessions x WHERE x.session=s.id),
                        is_brain=EXISTS(SELECT 1 FROM brain_sessions x WHERE x.session=s.id);
                    DROP TABLE session_labels;
                    DROP TABLE session_workspaces;
                    DROP TABLE session_environments;
                    DROP TABLE draft_sessions;
                    DROP TABLE brain_sessions;
                    ALTER TABLE attempts ADD COLUMN limit_source TEXT;
                    ALTER TABLE attempts ADD COLUMN reported INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE attempts ADD COLUMN cached INTEGER;
                    ALTER TABLE attempts ADD COLUMN reasoning INTEGER;
                    ALTER TABLE attempts ADD COLUMN cache_total INTEGER;
                    ALTER TABLE attempts ADD COLUMN cache_brief INTEGER;
                    ALTER TABLE attempts ADD COLUMN cache_extended INTEGER;
                    ALTER TABLE attempts ADD COLUMN previous TEXT;
                    ALTER TABLE attempts ADD COLUMN section TEXT;
                    ALTER TABLE attempts ADD COLUMN change_bytes INTEGER;
                    ALTER TABLE attempts ADD COLUMN report TEXT;
                    ALTER TABLE attempts ADD COLUMN proposal_tools TEXT;
                    ALTER TABLE attempts ADD COLUMN proposal_count INTEGER;
                    UPDATE attempts AS a SET
                        limit_source=(SELECT x.source FROM output_limits x WHERE x.attempt=a.id),
                        reported=EXISTS(SELECT 1 FROM usage_detail x WHERE x.attempt=a.id),
                        cached=(SELECT x.cached FROM usage_detail x WHERE x.attempt=a.id),
                        reasoning=(SELECT x.reasoning FROM usage_detail x WHERE x.attempt=a.id),
                        cache_total=(SELECT x.total FROM cache_writes x WHERE x.attempt=a.id),
                        cache_brief=(SELECT x.brief FROM cache_writes x WHERE x.attempt=a.id),
                        cache_extended=(SELECT x.extended FROM cache_writes x WHERE x.attempt=a.id),
                        previous=(SELECT x.previous FROM prompt_changes x WHERE x.attempt=a.id),
                        section=(SELECT x.section FROM prompt_changes x WHERE x.attempt=a.id),
                        change_bytes=(SELECT x.bytes FROM prompt_changes x WHERE x.attempt=a.id),
                        report=(SELECT x.report FROM section_reports x WHERE x.attempt=a.id),
                        proposal_tools=(SELECT x.tools FROM action_proposals x WHERE
                            x.attempt=a.id),
                        proposal_count=(SELECT x.count FROM action_proposals x WHERE
                            x.attempt=a.id);
                    DROP TABLE output_limits;
                    DROP TABLE usage_detail;
                    DROP TABLE cache_writes;
                    DROP TABLE prompt_changes;
                    DROP TABLE section_reports;
                    DROP TABLE action_proposals;
                    ALTER TABLE runs ADD COLUMN policy_revision TEXT;
                    ALTER TABLE runs ADD COLUMN run_reason TEXT;
                    ALTER TABLE runs ADD COLUMN activation_count INTEGER;
                    ALTER TABLE runs ADD COLUMN quiet INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE runs ADD COLUMN external_failed INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE runs ADD COLUMN remote_cancelled INTEGER NOT NULL DEFAULT 0;
                    ALTER TABLE runs ADD COLUMN remote_checkpoint TEXT;
                    ALTER TABLE runs ADD COLUMN call_limit INTEGER;
                    ALTER TABLE runs ADD COLUMN tool_limit INTEGER;
                    ALTER TABLE runs ADD COLUMN activity_limit INTEGER;
                    UPDATE runs AS r SET
                        policy_revision=(SELECT x.revision FROM policies x WHERE x.run=r.id),
                        run_reason=(SELECT x.reason FROM reasons x WHERE x.run=r.id),
                        activation_count=(SELECT x.activations FROM activity_charges x WHERE
                            x.run=r.id),
                        quiet=EXISTS(SELECT 1 FROM quiet_runs x WHERE x.run=r.id),
                        external_failed=EXISTS(SELECT 1 FROM external_failures x WHERE x.run=r.id),
                        remote_cancelled=EXISTS(SELECT 1 FROM remote_cancellations x WHERE
                            x.run=r.id),
                        remote_checkpoint=(SELECT x.checkpoint FROM remote_checkpoints x WHERE
                            x.run=r.id),
                        call_limit=(SELECT x.calls FROM brain_limits x WHERE x.run=r.id),
                        tool_limit=(SELECT x.tools FROM brain_limits x WHERE x.run=r.id),
                        activity_limit=(SELECT x.activities FROM brain_limits x WHERE x.run=r.id);
                    DROP TABLE policies;
                    DROP TABLE reasons;
                    DROP TABLE activity_charges;
                    DROP TABLE quiet_runs;
                    DROP TABLE external_failures;
                    DROP TABLE remote_cancellations;
                    DROP TABLE remote_checkpoints;
                    DROP TABLE brain_limits;
                    ALTER TABLE dialogue_turns ADD COLUMN position INTEGER;
                    UPDATE dialogue_turns SET position=(
                        SELECT position FROM dialogue_positions p WHERE p.seq=dialogue_turns.seq);
                    DROP TRIGGER position_dialogue;
                    DROP TABLE dialogue_positions;
                    CREATE INDEX dialogue_position ON dialogue_turns(thread,route,position);
                    CREATE TRIGGER position_dialogue AFTER INSERT ON dialogue_turns BEGIN
                        UPDATE dialogue_turns SET position=(
                            SELECT coalesce(max(position),0)+1 FROM dialogue_turns
                            WHERE thread=NEW.thread AND route IS NEW.route
                        ) WHERE seq=NEW.seq;
                    END;
                    """);
            }
            if (schema == 11)
                return Records.AddEvidencePayloads();
            return writer.Execute($"PRAGMA user_version={SupportedSchema}");
        });
}
