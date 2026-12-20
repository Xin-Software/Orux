using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // The bridge replies only after this transaction commits. The shell can then
    // proceed to the predicted effect, or stop when registration fails.
    private object Forecast(string run, string call, JsonElement data) => writer.Write(
        () =>
        {
            string id = Fields.Key(Fields.Text(data, "id", 128));
            string? key = Fields.Text(data, "key", 128);
            if (key != null)
            {
                Catalog.Secrets.Reject(Fields.Key(key));
                if (writer.Scalar(
                    """
                    SELECT 1 FROM invocations
                    WHERE parent=$0 AND visit='command' AND call_key=$1
                    """,
                    run,
                    key
                ) != null)
                    throw new ApiError(409, "already_admitted");
            }
            BrainReceipt source = Activation(run).Item;
            InsertPromise(source, id, BrainPromise.Forecast(data, call, key));
            return new { id, callId = call, key };
        }
    );

    // A task key belongs to the parent run. Only the invocation receipt can
    // supply the child run. Missing admission does not establish a failed task.
    private const string ForecastView = """
        CREATE TEMP VIEW action_observations AS
        SELECT p.id, c.id AS call, json_extract(p.proposal,'$.action.key') AS task_key,
            i.child AS child, x.exit_code, x.error,
            CASE
                WHEN i.child IS NOT NULL THEN r.state
                WHEN x.call IS NULL THEN CASE WHEN a.state='uncertain' THEN 'uncertain'
                    ELSE c.status END
                WHEN json_extract(p.proposal,'$.action.key') IS NOT NULL THEN 'not_admitted'
                WHEN x.exit_code IS NULL THEN 'uncertain'
                ELSE 'completed'
            END AS state
        FROM brain_promises p
        JOIN local_calls c ON c.id=json_extract(p.proposal,'$.action.callId') AND c.run=p.source
        JOIN runs a ON a.id=p.source
        LEFT JOIN process_results x ON x.call=c.id
        LEFT JOIN invocations i ON i.parent=p.source AND i.visit='command'
            AND i.call_key=json_extract(p.proposal,'$.action.key')
        LEFT JOIN runs r ON r.id=i.child;
        """;
}
