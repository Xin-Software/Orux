namespace Orux.Persistence.Sqlite;

[LedgerTable("OccurrenceEvidence")]
internal sealed partial class SqliteExecutionStore
{
    public List<EvidenceValueProjection> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run) =>
        db.Query<EvidenceValueProjection>(
            """
            SELECT e.availability, COALESCE(e.value,p.body) AS Value, e.result_case AS
                ResultCase FROM occurrence_evidence e
            LEFT JOIN evidence_payloads p ON p.id=e.payload_id AND p.run=@run
            WHERE e.visit=@occurrence AND e.direction=@direction AND e.port=@port
            """,
            new { occurrence, direction, port, run });

    public int InsertWriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId) =>
        db.Execute(
            """
            INSERT INTO occurrence_evidence(
                visit,direction,port,availability,value,result_case,payload_id
            ) VALUES(@visit,@direction,@port,@availability,@value,@resultCase,@payloadId)
            ON CONFLICT(visit,direction,port) DO UPDATE SET
                availability=excluded.availability,value=excluded.value,
                result_case=excluded.result_case,payload_id=excluded.payload_id
            """,
            new { visit, direction, port, availability, value, resultCase, payloadId });

    public int UpdateExpireEvidence(string run) =>
        db.Execute(
            """
            UPDATE occurrence_evidence SET availability='expired',value=NULL,payload_id=NULL
                WHERE visit IN (SELECT visit FROM activity_occurrences WHERE run=@run)
            """,
            new { run });
}
