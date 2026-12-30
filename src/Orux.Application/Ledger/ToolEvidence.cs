using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    /// <summary>Returns the service name and records the call for the run.</summary>
    public string ServiceName(string run) => commands.Send<ServiceNameCommand, string>(
            new ServiceNameCommand(run)).Require();

    internal string InvokeServiceName(string run)
    {
        DemandResource(run, "tool", "service_name");
        string call = AdmitLocalCall(run, "service_name");
        dispatchData.CompleteService(call, Now());
        const string result = "orux";
        executionChanges.Changed(run);
        return result;
    }
}
