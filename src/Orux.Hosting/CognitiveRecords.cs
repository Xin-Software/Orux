using Orux.Application;
using System.Text.Json.Nodes;

namespace Orux.Hosting;

internal sealed class CognitiveRecords(
    ICommandBus commands,
    DocumentRequests documents,
    RecordTools tools)
{
    private string GraphCall(BrainReceipt item, string operation, string method, string input)
    {
        try
        {
            return commands.Send<GraphOperationCommand, string>(
                new GraphOperationCommand(item.RunId!, operation, method, input)).Require();
        }
        catch (System.Text.Json.JsonException)
        {
            return RecordJson.Encode(new { error = "invalid_memory" });
        }
    }

    internal string Capability(
        string run,
        BrainReceipt item,
        BrainSettings settings,
        string method,
        string input)
    {
        try
        {
            if (ExperiencePolicy.GraphTool(method))
                return GraphCall(item, run, method, input);
            if (method == "research")
                return RecordJson.Encode(commands.Send<ResearchCommand, object>(
                    new ResearchCommand(run, item, input)).Require());
            if (method == "define")
                return RecordJson.Encode(documents.PersonalChange(item, run, method, input));
            JsonObject request = RecordJson.Object(input);
            return tools.InvokeRecordTool(run, item, settings, method, request);
        }
        catch (ApiError e) when (e.Message != "invalid_record_method")
        {
            return RecordJson.Encode(new { error = e.Message });
        }
    }
}
