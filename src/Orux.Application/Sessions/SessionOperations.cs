namespace Orux.Application.Sessions;

internal sealed partial class SessionOperations(
    ICommandBus commands,
    IQueryBus queries) : ISessionCommands, ISessionQueries
{
}
