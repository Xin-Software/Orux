using Orux.Core;

namespace Orux.Application.RunManagement;

internal sealed partial class RunDispatch(
    ICommandBus commands,
    IQueryBus queries,
    RunSignals runSignals) : IRunDispatch
{
}
