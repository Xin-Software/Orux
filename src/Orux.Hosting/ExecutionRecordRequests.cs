using Orux.Application;
using System.Text.Json;
using static Orux.Hosting.Protocol;

namespace Orux.Hosting;

internal sealed class ExecutionRecordRequests(
    IQueryBus queries,
    ICommandBus commands,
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
                return queries.Get<HistoryQuery, object>(
                    new(Owner, Id(p, "workflow"), (int)limit)).Require();
            case "execution/metrics":
                Run current = queries.Get<GetRunQuery, Run>(
                    new(Owner, Id(p, "runId"))).Require();
                return queries.Get<SnapshotQuery, Evidence>(
                    new(current.RunId)).Require();
            case "execution/annotate":
                return commands.Send<AnnotateCommand, Annotation>(
                    new(
                        Owner,
                        Id(p, "runId"),
                        Fields.Text(p, "note", 512)
                            ?? throw new ApiError(422, "missing_note"))).Require();
            case "execution/topology":
                Run pinned = queries.Get<GetRunQuery, Run>(
                    new(Owner, Id(p, "runId"))).Require();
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
                return queries.Get<ToolArtifactsQuery, object>(
                    new(Owner, Id(p, "runId"))).Require();
            case "execution/artifact":
                return queries.Get<ToolArtifactQuery, ArtifactSlice>(
                    new(
                        Owner,
                        Id(p, "runId"),
                        Id(p, "artifactId"),
                        Fields.Number(p, "offset", 0))).Require();
            default:
                return ExecutionRecordPages.ExecutionRecord(queries, commands, method, p);
        }
    }
}
