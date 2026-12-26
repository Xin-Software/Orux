namespace Orux.Application.Ledger;

internal sealed partial class ConversationAttention
{
    // Only the scheduler owns a hold. A model may legitimately use any reason as a checkpoint.

    // Yielding preserves admission until the cumulative active lease ends. Keep charge history
    // intact and let the scheduler renew the lease at the next affordable activation.
    internal void CheckOperatingLease(string run)
    {
        if (Limits.Weekly is not { Operating: true })
            return;
        writer.Usage.OperatingAdmissions.UpdateCheckOperatingLease(run, Limits.RunAgeSeconds);
    }
}
