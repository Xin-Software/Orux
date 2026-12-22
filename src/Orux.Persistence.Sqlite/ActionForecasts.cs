using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal object Predict(string runId, JsonElement data)
    {
        if (data.TryGetProperty("target", out _))
            return Forecast(runId, null, data);
        Dictionary<string, JsonElement> proposal =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)
            ?? throw new ApiError(422, "invalid_prediction");
        proposal["kind"] = JsonSerializer.SerializeToElement("expectation");
        return RecordObligations(runId, JsonSerializer.SerializeToElement(new[] { proposal }))[0];
    }

    // The bridge replies only after this transaction commits. The shell can then
    // proceed to the predicted effect, or stop when registration fails.
    private object Forecast(string run, string? call, JsonElement data) => writer.Write(
        () =>
        {
            BrainReceipt source = Activation(run).Item;
            if (!IsOperatorEvent(source.EventId))
                throw Denied();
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
            BrainPromise promise = BrainPromise.Forecast(data, call, key);
            bool inserted = InsertPromise(source, id, promise);
            RecordIntention(id, promise, data, inserted);
            writer.Exec(
                "INSERT OR IGNORE INTO forecast_links(id,call) VALUES($0,$1)",
                id,
                call
            );
            if (promise.Intention != null || promise.DesiredOutcome != null)
                return (object)new
                {
                    id,
                    callId = call,
                    key,
                    intention = promise.Intention,
                    prediction = promise.Prediction,
                    desiredOutcome = promise.DesiredOutcome,
                };
            return new { id, callId = call, key, prediction = promise.Prediction };
        }
    );

    private void RecordIntention(string id, BrainPromise promise, JsonElement data, bool inserted)
    {
        string? digest = null;
        if (data.TryGetProperty("intendedCommand", out _))
        {
            string? command = Fields.Text(data, "intendedCommand", 4096);
            if (promise.Action is not { Target: "shell", CallId: null }
                || string.IsNullOrWhiteSpace(command) || command.Contains('\0'))
                throw new ApiError(422, "invalid_intended_command");
            Catalog.Secrets.Reject(command);
            digest = CommandDigest(command);
        }
        if (!inserted)
        {
            const string query = "SELECT digest FROM forecast_intentions WHERE id=$0";
            if (writer.Scalar(query, id) as string != digest)
                throw new ApiError(409, "idempotency_conflict");
        }
        else if (digest != null)
            writer.Exec("INSERT INTO forecast_intentions(id,digest) VALUES($0,$1)", id, digest);
    }

    // A presentation is evidence for a prediction, never permission to edit a document.
    private void CheckForecastProcedure(string run, BrainPromise.ProcedureReference procedure)
    {
        if (writer.Scalar(
            """
            SELECT 1 FROM documents d JOIN document_versions v USING(id,revision)
            JOIN learned_documents l USING(id,revision)
            WHERE d.owner='local' AND d.personal=1 AND d.name=$0 AND d.id=$1 AND d.revision=$2
                AND NOT coalesce(json_extract(v.payload,'$.dormant'),0)
                AND coalesce(json_extract(v.payload,'$.profile'),$4)=$4
                AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=$1)
                AND (EXISTS(SELECT 1 FROM memory_presentations
                    WHERE run=$3 AND id=$1 AND revision=$2)
                OR EXISTS(SELECT 1 FROM learning_reads WHERE run=$3 AND id=$1 AND revision=$2))
            """,
            ProcedureMemory,
            procedure.Id,
            procedure.Revision,
            run,
            CommandProfile(run) ?? "none"
        ) == null)
            throw new ApiError(409, "procedure_unavailable");
    }

    private object ObserveEffect(string run, string call, JsonElement data) => writer.Write(
        () =>
        {
            Fields.Object(data, "id", "exitCode");
            string id = Fields.Key(Argument(data, "id"));
            long code = Fields.Number(data, "exitCode", 256);
            if (code > 255 || writer.Exec(
                """
                UPDATE forecast_links SET reported=$3 WHERE id=$0 AND call=$1
                  AND (reported IS NULL OR reported=$3)
                  AND id IN (SELECT id FROM brain_promises WHERE source=$2 AND state!='released'
                    AND json_extract(proposal,'$.action.target')='effect')
                """,
                id,
                call,
                run,
                code
            ) != 1)
                throw new ApiError(409, "invalid_effect_report");
            return new { id, callId = call, exitCode = code };
        }
    );

    private void SelectForecastCall(string run, string call) => writer.Exec(
        """
        UPDATE forecast_links SET call=$1 WHERE call IS NULL AND id IN (
            SELECT id FROM brain_promises WHERE source=$0 AND state='open'
            AND json_extract(proposal,'$.action.target') IN ('shell','effect')
        )
        """,
        run,
        call
    );

    // Admission runs under the command channel lock. A rejected attempt closes
    // only its own forecasts before a retry can reuse the logical key.
    private object AttemptTask(string run, string call, string brain, JsonElement data)
    {
        string key = Fields.Key(Argument(data, "key"));
        try
        {
            return RequestTask(run, call, brain, data);
        }
        catch (Exception error) when (error is ApiError or InvalidOperationException)
        {
            writer.Write(() => BindForecast(run, key, null, call));
            throw;
        }
    }

    private int BindForecast(string run, string? key, string? child, string? call = null) =>
        writer.Exec(
            """
            UPDATE forecast_links SET child=$2,call=$3,rejected=$2 IS NULL
            WHERE child IS NULL AND rejected=0 AND (call IS NULL OR call=$3)
            AND id IN (SELECT id FROM brain_promises WHERE source=$0 AND state='open'
                AND json_extract(proposal,'$.action.target')='delegate'
                AND json_extract(proposal,'$.action.key') IS $1)
            """,
            run,
            key,
            child,
            call
        );

    // Only older installations used a live join by key. Freeze that association
    // once during upgrade. New links bind at admission in the child's transaction.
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
        INSERT OR IGNORE INTO forecast_links(id,call,child)
        SELECT p.id,json_extract(p.proposal,'$.action.callId'),i.child FROM brain_promises p
        LEFT JOIN invocations i ON i.parent=p.source AND i.visit='command'
            AND i.call_key=json_extract(p.proposal,'$.action.key')
        WHERE json_extract(p.proposal,'$.action.callId') IS NOT NULL
            AND json_extract(p.proposal,'$.action.target') IS NULL;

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
}
