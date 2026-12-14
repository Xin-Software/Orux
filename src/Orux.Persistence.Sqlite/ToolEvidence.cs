namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    /// <summary>Returns the service name and records the call for the run.</summary>
    public string ServiceName(string run) => writer.Write(() => InvokeServiceName(run));

    private string InvokeServiceName(string run)
    {
        DemandResource(run, "tool", "service_name");
        string call = AdmitLocalCall(run, "service_name");
        writer.Exec(
            "UPDATE local_calls SET done=1,status='completed',settled=$1 WHERE id=$0",
            call,
            Now()
        );
        const string result = "orux";
        writer.Changed(run);
        return result;
    }
}
