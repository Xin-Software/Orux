using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    /// <summary>Returns the service name and records the call for the run.</summary>
    public string ServiceName(string run) => writer.Write(() => InvokeServiceName(run));

    private string InvokeServiceName(string run)
    {
        DemandResource(run, "tool", "service_name");
        string call = AdmitLocalCall(run, "service_name");
        writer.Dispatch.LocalCalls.UpdateInvokeServiceName(call, Now());
        const string result = "orux";
        writer.Changed(run);
        return result;
    }
}
