using Orux.Core;

namespace Orux.Application.Sessions;

internal sealed partial class SessionOperations(
    ICommandBus commands,
    IQueryBus queries) : ISessionStore
{
}
