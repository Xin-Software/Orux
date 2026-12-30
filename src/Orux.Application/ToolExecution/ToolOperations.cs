using Orux.Core;

namespace Orux.Application.ToolExecution;

internal sealed partial class ToolOperations(
    ICommandBus commands,
    IQueryBus queries,
    Catalog Catalog,
    ICommandRequests shellRequests,
    ICommandCredentials credentials) : IToolOperations
{
    ICommandRequests IToolOperations.Requests => shellRequests;
    ICommandCredentials IToolOperations.Credentials => credentials;
}
