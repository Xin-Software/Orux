using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.Resources.Commands;

internal sealed record BeginCommandCommand(string Run, string Command)
    : ICommand<string>;

internal sealed class BeginCommandHandler(
    IBrainStore brainStore,
    IDispatchStore dispatchStore,
    IPromiseStore promiseStore,
    IInvocationReader invocationData,
    ExecutionLimits Limits,
    LocalCallAdmission localCallAdmission)
    : ISyncCommandHandler<BeginCommandCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BeginCommandCommand message, CancellationToken cancellation)
    {
        string digest = CommandDigest(message.Command);
        if (brainStore.HasPriorCommand(
            invocationData.BudgetRoot(message.Run),
            digest))
            throw new InvalidOperationException("command_already_completed");
        string call = localCallAdmission.AdmitLocalCall(message.Run, BuiltInTools.Shell);
        promiseStore.MatchCommand(call, digest);
        if (Limits.Weekly != null)
            dispatchStore.BindCommandDigest(call, digest);
        return Result<string>.Success(call);
    }
}
