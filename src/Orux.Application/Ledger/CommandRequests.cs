using Orux.Core;

namespace Orux.Application.Ledger;

public sealed partial class LedgerToolOperations
{
    bool ICommandRequests.CanConnect(string run) =>
        queries.Get<CanConnectQuery, bool>(
            new CanConnectQuery(run)).Require();

    object ICommandRequests.Request(ShellCaller caller, IShellRequest request) =>
        shellRequests.Request(caller, request);
}
