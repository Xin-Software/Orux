using static Orux.Persistence.Sqlite.SqliteToolOperations;
using Orux.Application;
using System.Security.Cryptography;
using System.Text;
using Orux.Core;
using static Orux.Persistence.Sqlite.BrainInbox;
using static Orux.Persistence.Sqlite.ReflectionEvidence;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
{
    // A provider refusal before dispatch is safe to reconsider. An ambiguous effect is not.
    internal bool AwaitAllowance(BrainReceipt pending, Run run)
    {
        if (Runs.Ambiguous(run.RunId)
            || writer.Execution.Invocations.ReadAwaitAllowance(run.RunId) == null)
            return false;
        long reset = Budget.WeeklyReset();
        return writer.Commands.Send<AwaitAllowanceCommand, bool>(
            new AwaitAllowanceCommand(pending, run, reset)).Value;
    }

    /// <summary>Prevents replay of the same completed command after a weekly wait.</summary>
    public string BeginCommand(string run, string command) =>
        writer.Commands.Send<BeginCommandCommand, string>(
            new BeginCommandCommand(run, command)).Value;

    internal static string CommandDigest(string command) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command)));
}

internal sealed record AwaitAllowanceCommand(
    BrainReceipt Pending,
    Run Run,
    long Reset)
    : ICommand<bool>;

internal sealed class AwaitAllowanceHandler(SqliteWriteContext writer)
    : CommandHandler<AwaitAllowanceCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(AwaitAllowanceCommand message)
    {
        writer.Usage.BudgetWaits.InsertAwaitAllowance(
            message.Run.RunId,
            message.Pending.EventId,
            message.Reset);
        return writer.Brain.BrainInbox.UpdateAwaitAllowance(
                   message.Run.RunId,
                   DateTimeOffset.FromUnixTimeSeconds(message.Reset).ToString("O")) == 1;
    }
}

internal sealed record BudgetProgressQuery(BrainReceipt Item)
    : IQuery<object?>;

internal sealed class BudgetProgressHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : QueryHandler<BudgetProgressQuery, object?>
{
    /// <inheritdoc />
    protected override object? Execute(BudgetProgressQuery message)
    {
        BrainReceipt item = message.Item;
        lock (writer.Sync)
        {
            if (!IsOperatorEvent(item.EventId))
                return null;
            if (writer.Brain.BrainOrigins.ReadBudgetProgress(item.EventId, item.RunId)
                is not string run)
                return null;
            return ledger.ReflectionEvidence.RunEvidence(
                item.EventId,
                run,
                Math.Min(4096, EvidenceBudget));
        }
    }
}

internal sealed record BeginCommandCommand(string Run, string Command)
    : ICommand<string>;

internal sealed class BeginCommandHandler(
    SqliteWriteContext writer,
    ExecutionLimits Limits,
    SqliteToolOperations ledger)
    : CommandHandler<BeginCommandCommand, string>
{
    /// <inheritdoc />
    protected override string Execute(BeginCommandCommand message)
    {
        string digest = CommandDigest(message.Command);
        if (writer.Brain.BrainOrigins.ReadBeginCommand(
            writer.BudgetRoot(message.Run),
            digest) != null)
            throw new InvalidOperationException("command_already_completed");
        string call = ledger.AdmitLocalCall(message.Run, BuiltInTools.Shell);
        writer.Promise.ForecastIntentions.UpdateBeginCommand(call, digest);
        if (Limits.Weekly != null)
            writer.Dispatch.LocalCalls.InsertBeginCommand(call, digest);
        return call;
    }
}
