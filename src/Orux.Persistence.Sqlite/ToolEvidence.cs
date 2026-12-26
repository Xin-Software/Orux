using Orux.Application;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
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

internal sealed record ServiceNameCommand(string Run)
    : ICommand<string>;

internal sealed class ServiceNameHandler(SqliteToolOperations ledger)
    : CommandHandler<ServiceNameCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(ServiceNameCommand message)
    {
        string run = message.Run;
        return ledger.InvokeServiceName(run);
    }
}
