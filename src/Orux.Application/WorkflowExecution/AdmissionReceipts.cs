using System.Text.Json;

namespace Orux.Application.WorkflowExecution;

internal sealed class AdmissionReceipts(IRunMetadataReader metadata)
{
    internal Invocation Project(Invocation receipt)
    {
        string output =
            metadata.AdmissionReceipt(receipt.Child, receipt.Parent)
                .Select(r => JsonSerializer.Serialize(
                    WorkflowCalls.AcceptedTask(
                        receipt.Child,
                        receipt.Parent,
                        r.Session,
                        r.ParentSession,
                        r.Version))).Single();
        return receipt with
        {
            State = "completed",
            Output = output,
            Outcome = null,
            Operational = null,
            InvalidOutput = false,
        };
    }
}
