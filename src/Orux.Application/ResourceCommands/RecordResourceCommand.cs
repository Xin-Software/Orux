using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record RecordResourceCommand(
    string Run,
    Resource Resource)
    : ICommand<int>;

internal sealed class RecordResourceHandler(
    IExecutionStore executionStore,
    ISessionStateStore sessionStore,
    LedgerToolOperations ledger)
    : ICommandHandler<RecordResourceCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RecordResourceCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        Resource resource = message.Resource;
        ledger.DemandResource(run, resource.Type, resource.Id);
        if (resource.Type == "provider" && resource.Capabilities != null &&
            executionStore.GetSessionById(run) is string session)
        {
            sessionStore.InsertRecordResource(
                session,
                resource.Id,
                resource.Revision);
            if (!Equals(
                sessionStore.ReadRecordResource(session, resource.Id),
                resource.Revision))
                throw new InvalidDataException("provider_binding_changed");
        }
        ledger.WriteResolution(run, resource);
        return Result<int>.Success(0);
    }
}
