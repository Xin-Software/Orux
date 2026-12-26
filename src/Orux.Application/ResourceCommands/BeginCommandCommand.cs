using static Orux.Application.Ledger.LedgerToolOperations;
using Orux.Core;

namespace Orux.Application.ResourceCommands;

internal sealed record BeginCommandCommand(string Run, string Command)
    : ICommand<string>;

internal sealed class BeginCommandHandler(
    BrainTables brainTables,
    DispatchTables dispatchTables,
    PromiseTables promiseTables,
    LedgerStorage writer,
    ExecutionLimits Limits,
    LedgerToolOperations ledger)
    : ICommandHandler<BeginCommandCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(BeginCommandCommand message, CancellationToken cancellation)
    {
        string digest = CommandDigest(message.Command);
        if (brainTables.BrainOrigins.ReadBeginCommand(
            writer.BudgetRoot(message.Run),
            digest) != null)
            throw new InvalidOperationException("command_already_completed");
        string call = ledger.AdmitLocalCall(message.Run, BuiltInTools.Shell);
        promiseTables.ForecastIntentions.UpdateBeginCommand(call, digest);
        if (Limits.Weekly != null)
            dispatchTables.LocalCalls.InsertBeginCommand(call, digest);
        return Result<string>.Success(call);
    }
}
