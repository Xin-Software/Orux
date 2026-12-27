using Orux.Contracts;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteRunReader
{
    /// <inheritdoc />
    public (Run Run, string Prompt)? Next(bool foreground, bool? discovery, bool allowStart)
    {
        Row? row = db.Query<Row>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome,prompt FROM runs WHERE state IN ('queued',
                'running','resuming','cancelling') AND (state!='queued' OR id NOT IN (SELECT
                child FROM invocations WHERE armed=0)) AND (state!='cancelling' OR NOT
                orux_active_operation(id)) AND (state!='cancelling' OR NOT EXISTS(SELECT 1 FROM
                invocations i JOIN runs c ON c.id=i.child WHERE i.parent=runs.id AND
                i.child<>i.root AND c.state IN ('running','resuming','queued','cancelling',
                'suspended'))) AND id NOT IN (SELECT run FROM dispatching) AND NOT
                EXISTS(SELECT 1 FROM checkout_requests q JOIN checkouts c USING(resource) WHERE
                q.root=coalesce((SELECT root FROM invocations WHERE child=runs.id),runs.id) AND
                c.holder IS NOT NULL AND c.holder<>q.root) AND (NOT @foreground OR id NOT IN
                (SELECT i.child FROM invocations i JOIN invocations d ON d.child=i.root WHERE
                d.root=d.child)) AND (@discovery IS NULL OR @discovery=EXISTS(SELECT 1 FROM
                brain_origins WHERE discovery_item IS NOT NULL AND run=coalesce((SELECT root
                    FROM invocations WHERE
                child=runs.id),runs.id))) AND (@allowStart OR state!='queued' OR id NOT IN
                (SELECT root FROM operating_holds WHERE released IS NULL)) ORDER BY created
                LIMIT 1
            """,
            new { foreground, discovery, allowStart }).SingleOrDefault();
        return row == null ? null : (Project(row, null), row.Prompt);
    }

    /// <inheritdoc />
    public (Run Run, string Id, string Revision, int Polls)? DueExternal(string due)
    {
        Row? row = db.Query<Row>(
            """
            SELECT id,workflow,version,state,created,result,session, (SELECT value FROM
                block_values WHERE run=runs.id AND name='reply.outcome' AND
                runs.state='completed') AS Outcome,remote AS externalId,x.revision AS
                externalRevision,polls AS externalPolls FROM runs JOIN external x ON
                x.run=runs.id WHERE state='suspended' AND due<=@due ORDER BY due LIMIT 1
            """,
            new { due }).SingleOrDefault();
        return row == null ? null
            : (Project(row, null), row.ExternalId, row.ExternalRevision, row.ExternalPolls);
    }

    /// <inheritdoc />
    public List<Run> RunningRecoveries() => Recover("running");

    /// <inheritdoc />
    public List<Run> Suspended() => Recover("suspended");

    private List<Run> Recover(string state)
    {
        lock (db.Sync)
        {
            return db.Query<Row>(
                """
                SELECT id,workflow,version,state,created,result,session FROM runs WHERE state=@state
                """,
                new { state }).ConvertAll(row => Project(row, null));
        }
    }
}
