using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class RunDispatch(
    ICommandBus commands,
    IQueryBus queries,
    RunSignals runSignals) : IRunDispatch
{
}
