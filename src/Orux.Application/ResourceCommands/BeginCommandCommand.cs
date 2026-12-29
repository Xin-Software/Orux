using static Orux.Application.Ledger.LedgerToolOperations;
using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record BeginCommandCommand(string Run, string Command)
    : ICommand<string>;

internal sealed class BeginCommandHandler(
    IBrainStore brainStore,
    IDispatchStore dispatchStore,
    IPromiseStore promiseStore,
    IExecutionReader executionReader,
    ExecutionLimits Limits,
    LedgerToolOperations ledger)
    : ISyncCommandHandler<BeginCommandCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BeginCommandCommand message, CancellationToken cancellation)
    {
        string digest = CommandDigest(message.Command);
        if (brainStore.HasPriorCommand(
            executionReader.BudgetRoot(message.Run),
            digest))
            throw new InvalidOperationException("command_already_completed");
        string call = ledger.AdmitLocalCall(message.Run, BuiltInTools.Shell);
        promiseStore.MatchCommand(call, digest);
        if (Limits.Weekly != null)
            dispatchStore.BindCommandDigest(call, digest);
        return Result<string>.Success(call);
    }
}
