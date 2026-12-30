using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class SessionOperations(
    ICommandBus commands,
    IQueryBus queries) : ISessionStore
{
}
