using Orux.Application;
using System.Text.Json;
using static Orux.Hosting.Protocol;
using static Orux.Hosting.RpcWire;

namespace Orux.Hosting;

internal static class ExecutionRecordPages
{
    private static int PageLimit(JsonElement p)
    {
        long limit = Fields.Number(p, "limit", 50);
        if (limit is < 1 or > 100)
            throw new ApiError(422, "invalid_record_page");
        return (int)limit;
    }

    internal static object? ExecutionRecord(
        IQueryBus queries,
        ICommandBus commands,
        string method,
        JsonElement p)
    {
        switch (method)
        {
            case "execution/list":
                return queries.Get<ExecutionsQuery, RecordPage<ExecutionRecord>>(
                    new(
                        Owner,
                        Fields.Text(p, "after", 128),
                        PageLimit(p),
                        Fields.Text(p, "workflow", 128),
                        Fields.Text(p, "status", 32))).Require();
            case "execution/detail":
                return queries.Get<ExecutionQuery, ExecutionRecord>(
                    new(Owner, Id(p, "executionId"))).Require();
            case "execution/occurrences":
                return queries.Get<OccurrencesQuery, RecordPage<ActivityOccurrence>>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Fields.Text(p, "after", 128),
                        PageLimit(p))).Require();
            case "execution/occurrence":
                return queries.Get<OccurrenceQuery, ActivityOccurrence>(
                    new(Owner, Id(p, "executionId"), Id(p, "occurrenceId"))).Require();
            case "execution/value-evidence":
                return queries.Get<EvidenceValueQuery, ValueEvidence>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Id(p, "occurrenceId"),
                        Id(p, "direction"),
                        Id(p, "portId"))).Require();
            case "execution/models":
                return queries.Get<ModelInvocationsQuery, RecordPage<ModelInvocationRecord>>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Fields.Text(p, "after", 128),
                        PageLimit(p))).Require();
            case "execution/tool-evidence":
                return queries.Get<ToolEvidenceQuery, ToolValueEvidence>(
                    new(Owner, Id(p, "executionId"), Id(p, "invocationId"))).Require();
            case "execution/expire-evidence":
                _ = commands.Send<ExpireEvidenceCommand, int>(
                    new(Owner, Id(p, "executionId"))).Require();
                return new { expired = true };
            case "execution/tools":
                return queries.Get<ToolInvocationsQuery, RecordPage<ToolInvocationRecord>>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Fields.Text(p, "after", 128),
                        PageLimit(p))).Require();
            case "execution/model-evidence":
                return queries.Get<ModelEvidenceQuery, ModelValueEvidence>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Id(p, "invocationId"),
                        Id(p, "direction"))).Require();
            case "execution/children":
                return queries.Get<ChildInvocationsQuery, RecordPage<Invocation>>(
                    new(
                        Owner,
                        Id(p, "executionId"),
                        Fields.Text(p, "after", 128),
                        PageLimit(p))).Require();
            default:
                throw new RpcError(-32601, "method_not_found");
        }
    }
}
