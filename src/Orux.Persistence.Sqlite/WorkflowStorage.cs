using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BlockCommands
{
    internal void InitializeWorkflows()
    {
        writer.Execute(
            """
            CREATE TABLE IF NOT EXISTS workflow_clock(tick INTEGER PRIMARY KEY AUTOINCREMENT);
            CREATE TABLE IF NOT EXISTS workflow_drafts(id TEXT PRIMARY KEY,revision INTEGER NOT
            NULL,basis TEXT,design TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS workflow_files(id TEXT PRIMARY KEY,version TEXT NOT NULL,path
            TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS workflow_revisions(version TEXT PRIMARY KEY,id TEXT NOT
            NULL,body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS procedure_trials(
                parent TEXT REFERENCES runs(id),binding TEXT,grant_id TEXT,creation INTEGER,
                PRIMARY KEY(parent,binding)
            );
            CREATE TABLE IF NOT EXISTS procedure_decisions(
                run TEXT PRIMARY KEY REFERENCES runs(id),workflow TEXT NOT NULL,
                grant_id TEXT NOT NULL,fingerprint TEXT NOT NULL,decision TEXT,version TEXT);
            CREATE TABLE IF NOT EXISTS pending_publications(
                id TEXT PRIMARY KEY,version TEXT,previous TEXT,revision INTEGER,design TEXT,
                author TEXT,rationale TEXT,evidence TEXT,created TEXT);
            CREATE TABLE IF NOT EXISTS managed_publications(
                id TEXT NOT NULL,version TEXT NOT NULL,previous TEXT NOT NULL,
                author TEXT NOT NULL,rationale TEXT NOT NULL,evidence TEXT NOT NULL,
                created TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS publication_target ON managed_publications(id,version);
            CREATE TABLE IF NOT EXISTS workflow_history(id TEXT NOT NULL,version TEXT NOT
            NULL,published TEXT NOT NULL,PRIMARY KEY(id,version));
            CREATE TABLE IF NOT EXISTS block_questions(id TEXT PRIMARY KEY,run TEXT REFERENCES
            runs(id),block TEXT,kind TEXT,title TEXT,description TEXT,options TEXT,state TEXT,answer
            TEXT,key TEXT,actor TEXT,created TEXT,expires TEXT,visit TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS activity_occurrences(run TEXT REFERENCES runs(id),visit TEXT
            PRIMARY KEY,block TEXT,title TEXT,number INTEGER,
                status TEXT NOT NULL DEFAULT 'running',result_case TEXT,behavior TEXT,outcomes TEXT
                NOT NULL DEFAULT '[]',
                started TEXT NOT NULL,updated TEXT NOT NULL,completed TEXT,duration REAL NOT NULL
                DEFAULT 0,
                activations INTEGER NOT NULL DEFAULT 0,provenance TEXT,binding TEXT,phases TEXT NOT
                NULL DEFAULT '{}');
            CREATE TABLE IF NOT EXISTS occurrence_evidence(visit TEXT REFERENCES
            activity_occurrences(visit),direction TEXT,port TEXT,
                availability TEXT NOT NULL,value TEXT,result_case TEXT NOT NULL,
                payload_id INTEGER REFERENCES evidence_payloads(id),PRIMARY
                KEY(visit,direction,port));
            CREATE TABLE IF NOT EXISTS evidence_payloads(
                id INTEGER PRIMARY KEY,run TEXT NOT NULL REFERENCES runs(id),
                digest BLOB NOT NULL,body TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS evidence_lookup ON evidence_payloads(run,digest);
            CREATE INDEX IF NOT EXISTS evidence_references
                ON occurrence_evidence(payload_id) WHERE payload_id IS NOT NULL;
            CREATE TRIGGER IF NOT EXISTS evidence_replaced
            AFTER UPDATE OF payload_id ON occurrence_evidence
            WHEN OLD.payload_id IS NOT NULL AND OLD.payload_id IS NOT NEW.payload_id
            BEGIN
                DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                    (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
            END;
            CREATE TRIGGER IF NOT EXISTS evidence_removed
            AFTER DELETE ON occurrence_evidence WHEN OLD.payload_id IS NOT NULL
            BEGIN
                DELETE FROM evidence_payloads WHERE id=OLD.payload_id AND NOT EXISTS
                    (SELECT 1 FROM occurrence_evidence WHERE payload_id=OLD.payload_id);
            END;
            CREATE TABLE IF NOT EXISTS block_values(run TEXT REFERENCES runs(id),name TEXT,value
            TEXT,PRIMARY KEY(run,name));
            """);
    }

    /// <summary>Starts an activity visit and returns its occurrence number.</summary>
    public int BeginVisit(string run, string visit, WorkflowRow row) =>
        writer.Write(
            () =>
        {
            writer.Execution.ActivityOccurrences.InsertBeginVisit(
                run,
                visit,
                row.Id,
                row.Title,
                Now());
            writer.Changed(run);
            return Convert.ToInt32(
                writer.Execution.ActivityOccurrences.GetNumberByVisit(visit));
        });

    /// <summary>Records the input supplied to an activity visit.</summary>
    public void VisitInput(
        string visit,
        string field,
        string value) => CaptureValue(
            visit,
            "input",
            field,
            value);

    /// <summary>Records an activity output for the selected port and result case.</summary>
    public void VisitOutput(
        string visit,
        string output,
        string port = "result",
        string resultCase = "success") => CaptureValue(
            visit,
            "output",
            port,
            output,
            resultCase);

    private void CaptureValue(
        string visit,
        string direction,
        string port,
        string value,
        string resultCase = "success") => writer.Write(
            () =>
    {
        if (writer.Execution.ActivityOccurrences.GetRunByVisit(visit) is string run)
            writer.Changed(
                run);
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            Catalog.Secrets,
            JsonSerializer.Deserialize<JsonElement>(
                value));
        return WriteEvidence(visit, direction, port, evidence, resultCase);
    });

    private int WriteEvidence(
        string visit,
        string direction,
        string port,
        CapturedEvidence evidence,
        string resultCase)
    {
        long? payload = Records.EvidencePayload(visit, evidence.Body);
        return writer.Execution.OccurrenceEvidence.InsertWriteEvidence(
                   visit,
                   direction,
                   port,
                   evidence.Availability,
                   payload == null ? evidence.Body : null,
                   resultCase,
                   payload);
    }

    /// <inheritdoc/>
    public void RouteVisit(
        string run,
        string visit,
        WorkflowRow row,
        JsonElement output,
        WorkflowRoute[] routes)
    {
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            Catalog.Secrets,
            output);
        writer.Write(
            () =>
            {
                foreach (WorkflowRoute route in routes)
                {
                    WriteEvidence(visit, "output", route.Id, evidence, "success");
                    if (route.To == "$finish")
                        SetReplyCore(run, visit, row.Outcome);
                    else
                        Tools.RouteGrants(run, row.Id, route.To!, route.Grants);
                    Records.RecordOccurrenceSemantics(
                        run,
                        visit,
                        "block.routed",
                        new { exit = route.Id });
                }
                writer.Changed(run);
                return 0;
            });
    }

    /// <summary>Gets captured input or output evidence for an activity visit.</summary>
    public ValueEvidence EvidenceValue(
        string owner,
        string run,
        string occurrence,
        string direction,
        string port)
    {
        if (direction is not ("input" or "output") || port.Length is < 1 or > 128)
            throw new ApiError(
                422,
                "invalid_evidence_reference");
        lock (writer.Sync)
        {
            ActivityOccurrence observed = Records.Occurrence(owner, run, occurrence);
            JsonElement? contract = EvidenceContract(run, observed, direction, port);
            return writer.Execution.OccurrenceEvidence.EvidenceValue(
                       occurrence,
                       direction,
                       port,
                       run).Select(r => new ValueEvidence(
                           occurrence,
                           port,
                           direction,
                           r.Availability,
                           r.Value is null ? null : JsonSerializer.Deserialize<JsonElement>(
                               r.Value!),
                           r.ResultCase,
                           contract)).SingleOrDefault() ?? new(
                               occurrence,
                               port,
                               direction,
                               "unavailable",
                               null,
                               null,
                               contract);
        }
    }

    /// <summary>Expires captured evidence for a run owned by the caller.</summary>
    public void ExpireEvidence(string owner, string run) => writer.Write(
        () =>
    {
        Run execution = Runs.Get(owner, run);
        if (execution.State is not ("completed" or "failed" or "cancelled") || Runs.Ambiguous(run))
            throw new ApiError(409, "execution_evidence_protected");
        writer.Execution.OccurrenceEvidence.UpdateExpireEvidence(run);
        writer.Dispatch.LocalCalls.UpdateExpireEvidence(run);
        writer.Usage.ModelEvidence.UpdateExpireEvidence(run);
        writer.Changed(run);
        return 0;
    });

    private JsonElement? EvidenceContract(
        string run,
        ActivityOccurrence observed,
        string direction,
        string port)
    {
        JsonElement? contract = null;
        WorkflowDesign? design = Catalog.DesignFor(BlockVersion(run));
        WorkflowRow? row = design?.Rows.SingleOrDefault(r => r.Id == observed.ActivityId);
        if (row != null)
        {
            var typed = new TypedWorkflow(design!, Catalog);
            if (direction == "output" && row.Routes.Any(
                r => r.Id == port) && port is not ("operational" or "failed"))
                contract = typed.Output(row, port).Document;
            else if (direction == "input" && port == "input")
                contract = typed.Input(
                    row)?.Document;
        }
        return contract;
    }
}
