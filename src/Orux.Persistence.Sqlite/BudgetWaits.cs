using System.Security.Cryptography;
using System.Text;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    // A provider refusal before dispatch is safe to reconsider. An ambiguous effect is not.
    private bool AwaitAllowance(BrainReceipt pending, Run run)
    {
        if (Ambiguous(run.RunId)
            || writer.Execution.Invocations.ReadAwaitAllowance(run.RunId) == null)
            return false;
        long reset = WeeklyReset();
        return writer.Write(
            () =>
            {
                writer.Usage.BudgetWaits.InsertAwaitAllowance(run.RunId, pending.EventId, reset);
                return writer.Brain.BrainInbox.UpdateAwaitAllowance(
                           run.RunId,
                           DateTimeOffset.FromUnixTimeSeconds(reset).ToString("O")) == 1;
            });
    }

    internal object? BudgetProgress(BrainReceipt item)
    {
        lock (writer.Sync)
        {
            if (!IsOperatorEvent(item.EventId))
                return null;
            if (writer.Brain.BrainOrigins.ReadBudgetProgress(item.EventId, item.RunId)
                is not string run)
                return null;
            return RunEvidence(item.EventId, run, Math.Min(4096, EvidenceBudget));
        }
    }

    /// <summary>Prevents replay of the same completed command after a weekly wait.</summary>
    public string BeginCommand(string run, string command) => writer.Write(
        () =>
        {
            string digest = CommandDigest(command);
            if (writer.Brain.BrainOrigins.ReadBeginCommand(writer.BudgetRoot(run), digest) != null)
                throw new InvalidOperationException("command_already_completed");
            string call = AdmitLocalCall(run, BuiltInTools.Shell);
            writer.Promise.ForecastIntentions.UpdateBeginCommand(call, digest);
            if (Limits.Weekly != null)
                writer.Usage.CommandDigests.InsertBeginCommand(call, digest);
            return call;
        });

    private static string CommandDigest(string command) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command)));
}
