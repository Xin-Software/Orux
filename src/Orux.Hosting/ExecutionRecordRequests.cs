using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using static Orux.Hosting.Protocol;

namespace Orux.Hosting;

internal sealed class ExecutionRecordRequests(
    IRunAdmission runs,
    SqliteExecutionRecords records,
    SqliteBlockState blocks,
    SqliteToolOperations tools,
    Catalog catalog)
{
    internal object? Handle(string method, JsonElement p)
    {
        switch (method)
        {
            case "execution/history":
                long limit = Fields.Number(p, "limit", 16);
                if (limit > 32)
                    throw new ApiError(422, "history_limit");
                return records.History(Owner, Id(p, "workflow"), (int)limit);
            case "execution/metrics":
                Run current = runs.Get(Owner, Id(p, "runId"));
                return records.Snapshot(current.RunId);
            case "execution/annotate":
                return records.Annotate(
                    Owner,
                    Id(p, "runId"),
                    Fields.Text(p, "note", 512) ?? throw new ApiError(422, "missing_note"));
            case "execution/topology":
                Run pinned = runs.Get(Owner, Id(p, "runId"));
                WorkflowDesign? design = catalog.DesignFor(pinned.WorkflowVersion);
                return new
                {
                    pinned.WorkflowVersion,
                    design = design == null
                        ? null
                        : new
                        {
                            design.Start,
                            rows = design.Rows.Select(
                                row => new
                                {
                                    row.Id,
                                    row.Kind,
                                    row.Title,
                                    routes = row.Routes.Select(
                                        route => new
                                        {
                                            route.Id,
                                            route.Label,
                                            route.To,
                                        }),
                                }),
                        },
                };
            case "execution/artifacts":
                return tools.ToolArtifacts(Owner, Id(p, "runId"));
            case "execution/artifact":
                return tools.ToolArtifact(
                    Owner,
                    Id(p, "runId"),
                    Id(p, "artifactId"),
                    Fields.Number(p, "offset", 0));
            default:
                return ExecutionRecord(records, blocks, method, p);
        }
    }
}
