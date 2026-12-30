using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowExecution;

internal sealed partial class WorkflowCalls
{
    internal JsonElement AdmitTask(string run, WorkflowCall request, TaskPermit permit)
    {
        Invocation receipt =
            commands.Send<AdmitCallsCommand, List<Invocation>>(
                new AdmitCallsCommand(
                    run,
                    "command",
                    request.Key,
                    [request],
                    true,
                    permit)).Require().Single();
        return JsonSerializer.Deserialize<JsonElement>(AdmissionReceipt(receipt).Output!);
    }
}
