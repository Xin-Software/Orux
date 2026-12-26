using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal object Predict(ActivityCaller caller, PredictAction command)
    {
        string runId = caller.Run;
        JsonElement data = command.Proposal;
        if (data.TryGetProperty("target", out _))
            return Forecast(runId, null, command);
        Dictionary<string, JsonElement> proposal =
            JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)
            ?? throw new ApiError(422, "invalid_prediction");
        proposal["kind"] = JsonSerializer.SerializeToElement("expectation");
        return RecordObligations(runId, JsonSerializer.SerializeToElement(new[] { proposal }))[0];
    }

    // The bridge replies only after this transaction commits. The shell can then
    // proceed to the predicted effect, or stop when registration fails.
    private object Forecast(string run, string? call, PredictAction command) => writer.Write(
        () =>
        {
            JsonElement data = command.Proposal;
            BrainReceipt source = Activation(run).Item;
            if (!IsOperatorEvent(source.EventId))
                throw Denied();
            string id = Fields.Key(Fields.Text(data, "id", 128));
            string? key = Fields.Text(data, "key", 128);
            if (key != null)
            {
                Catalog.Secrets.Reject(Fields.Key(key));
                if (writer.Execution.Invocations.ReadForecast(run, key) != null)
                    throw new ApiError(409, "already_admitted");
            }
            BrainPromise promise = BrainPromise.Forecast(data, call, key);
            bool inserted = InsertPromise(source, id, promise);
            RecordIntention(id, promise, data, inserted);
            writer.Promise.ForecastLinks.InsertForecast(id, call);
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
        });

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
            if (writer.Promise.ForecastIntentions.GetDigestById(id) as string != digest)
                throw new ApiError(409, "idempotency_conflict");
        }
        else if (digest != null)
            writer.Promise.ForecastIntentions.InsertRecordIntention(id, digest);
    }

    // A presentation is evidence for a prediction, never permission to edit a document.
    private void CheckForecastProcedure(string run, BrainPromise.ProcedureReference procedure)
    {
        if (writer.Document.Documents.ReadCheckForecastProcedure(
                ProcedureMemory,
                procedure.Id,
                procedure.Revision,
                run,
                CommandProfile(run) ?? "none") == null)
            throw new ApiError(409, "procedure_unavailable");
    }

    private object ObserveEffect(ShellCaller caller, ReportEffect report) => writer.Write(
        () =>
        {
            (string run, string call) = caller;
            (string id, long code) = report;
            if (code is < 0 or > 255
                || writer.Promise.ForecastLinks.UpdateObserveEffect(id, call, run, code) != 1)
                throw new ApiError(409, "invalid_effect_report");
            return new { id, callId = call, exitCode = code };
        });

    private void SelectForecastCall(string run, string call) =>
        writer.Promise.ForecastLinks.UpdateSelectForecastCall(run, call);

    // Admission runs under the command channel lock. A rejected attempt closes
    // only its own forecasts before a retry can reuse the logical key.
    private object AttemptTask(ShellCaller caller, string brain, DelegateTask task)
    {
        (string run, string call) = caller;
        (string key, JsonElement data) = task;
        try
        {
            return RequestTask(run, call, brain, key, data);
        }
        catch (Exception error) when (error is ApiError or InvalidOperationException)
        {
            writer.Write(() => BindForecast(run, key, null, call));
            throw;
        }
    }

    private int BindForecast(string run, string? key, string? child, string? call = null) =>
        writer.Promise.ForecastLinks.UpdateBindForecast(run, key, child, call);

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
}
