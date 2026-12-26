using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
{
    /// <summary>Returns the service name and records the call for the run.</summary>
    public string ServiceName(string run) => writer.Commands.Send<ServiceNameCommand, string>(
            new ServiceNameCommand(run)).Value;

    internal string InvokeServiceName(string run)
    {
        DemandResource(run, "tool", "service_name");
        string call = AdmitLocalCall(run, "service_name");
        writer.Dispatch.LocalCalls.UpdateInvokeServiceName(call, Now());
        const string result = "orux";
        writer.Changed(run);
        return result;
    }
}
