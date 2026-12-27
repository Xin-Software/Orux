using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.Ledger;

/// <summary>Provides ledger tool operations operations.</summary>
public sealed partial class LedgerToolOperations
{
    // A provider refusal before dispatch is safe to reconsider. An ambiguous effect is not.
    internal bool AwaitAllowance(BrainReceipt pending, Run run)
    {
        if (Runs.Ambiguous(run.RunId)
            || !writer.Execution.HasExhaustedBudget(run.RunId))
            return false;
        long reset = Budget.WeeklyReset();
        return writer.Commands.Send<AwaitAllowanceCommand, bool>(
            new AwaitAllowanceCommand(pending, run, reset)).Require();
    }

    /// <summary>Prevents replay of the same completed command after a weekly wait.</summary>
    public string BeginCommand(string run, string command) =>
        writer.Commands.Send<BeginCommandCommand, string>(
            new BeginCommandCommand(run, command)).Require();

    internal static string CommandDigest(string command) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command)));
}
