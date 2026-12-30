namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    /// <summary>Returns the service name and records the call for the run.</summary>
    public string ServiceName(string run) => commands.Send<ServiceNameCommand, string>(
            new ServiceNameCommand(run)).Require();
}
