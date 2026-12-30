using Orux.Application;
using System.Text.Json;

namespace Orux.Tools;

internal static class ShellRequests
{
    internal static IShellRequest Parse(JsonElement request)
    {
        Fields.Object(request, "method", "params");
        string method = Required(request, "method");
        JsonElement data = request.GetProperty("params");
        switch (method)
        {
            case "predict":
                return new PredictAction(data);
            case "delegate":
                // Validate the rest inside admission so rejected attempts close their forecasts.
                return new DelegateTask(Fields.Key(Required(data, "key")), data);
            case "observe":
                Fields.Object(data, "id", "exitCode");
                return new ReportEffect(
                    Fields.Key(Required(data, "id")),
                    Fields.Number(data, "exitCode", 256));
            case "document":
                Fields.Object(data, "id");
                return new GetDocument(Required(data, "id"));
            default:
                return Page(method, data);
        }
    }

    private static IShellQuery Page(string method, JsonElement data)
    {
        long offset = Fields.Number(data, "offset", 0);
        if (method == "search")
        {
            Fields.Object(data, "query", "offset");
            return new SearchEvidence(Required(data, "query"), offset);
        }
        if (method == "work")
        {
            Fields.Object(data, "offset", "parent", "key");
            return new ListWork(
                offset,
                Fields.Text(data, "parent", 128),
                Fields.Text(data, "key", 128));
        }
        Fields.Object(data, "offset");
        return method switch
        {
            "interactions" => new ListInteractions(offset),
            "workflows" => new ListWorkflows(offset),
            "promises" => new ListPromises(offset),
            _ => throw new ApiError(403, "forbidden"),
        };
    }

    private static string Required(JsonElement data, string field) =>
        Fields.Text(data, field, 128) ?? throw new ApiError(422, "missing_" + field);
}
