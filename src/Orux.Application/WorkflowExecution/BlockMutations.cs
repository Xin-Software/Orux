namespace Orux.Application.WorkflowExecution;

internal sealed class BlockMutations(
    IExecutionChanges executionChanges,
    IWorkflowStateStore workflowData,
    IEvidenceStore evidenceData,
    OccurrenceRecords occurrenceRecords)
{
    internal int SetReplyCore(string run, string visit, string? outcome)
    {
        var reply = new WorkflowReply(run, visit, outcome);
        if (workflowData.LoadReply(run) is { } prior)
            reply.ValidateReplay(prior);
        else
            workflowData.SaveReply(reply);
        executionChanges.ChildProjectionChanged(run);
        return 0;
    }

    internal string? PriorMutation(string run, string visit, string key)
    {
        // Empty text cannot encode a JSON value. A retired receipt still prevents replay.
        return workflowData.PriorMutation(run, visit)
            .Select(row => (Variable: row.Variable, Value: row.Value)).SingleOrDefault() switch
        {
            (null, _) => null,
            (_, "") => throw new InvalidDataException("mutation_receipt_retired"),
            var (name, value) when name == key => value,
            _ => throw new InvalidDataException("mutation_receipt_conflict"),
        };
    }

    internal int WriteEvidence(
        string visit,
        string direction,
        string port,
        CapturedEvidence evidence,
        string resultCase)
    {
        long? payload = occurrenceRecords.EvidencePayload(visit, evidence.Body);
        return evidenceData.WriteEvidence(
                   visit,
                   direction,
                   port,
                   evidence.Availability,
                   payload == null ? evidence.Body : null,
                   resultCase,
                   payload);
    }
}
