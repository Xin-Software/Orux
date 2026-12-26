using static Orux.Application.Ledger.BrainInbox;
using Orux.Core;
using static Orux.Application.Ledger.BrainConfiguration;
using static Orux.Application.Ledger.LedgerRunLifecycle;

namespace Orux.Application.BrainCommands;

internal sealed record ReceiveBrainMessageCommand(
    BrainMessage Message,
    string? Grant)
    : ICommand<BrainReceipt>;

internal sealed class ReceiveBrainMessageHandler(
    BrainStore brainStore,
    LedgerStorage writer,
    GrantAuthority Access,
    BudgetPolicy Budget,
    ConversationAttention Attention,
    LedgerRunLifecycle Runs,
    BrainInbox ledger)
    : ICommandHandler<ReceiveBrainMessageCommand, BrainReceipt>
{
    /// <inheritdoc />
    public Result<BrainReceipt> Handle(
        ReceiveBrainMessageCommand requestData,
        CancellationToken cancellation)
    {
        BrainMessage message = requestData.Message;
        string? grant = requestData.Grant;
        BrainReceipt? prior =
            brainStore.BrainInbox.ReceiveBrainMessage(message.EventId)
                .Select(Receipt).SingleOrDefault();
        if (prior != null)
            return Result<BrainReceipt>.Success(ledger.CheckRetry(message, prior));
        BrainConfig config = brainStore.RequireBrain();
        if (!config.Enabled)
            throw new ApiError(409, "brain_disabled");
        if (grant != null)
        {
            if (message.Remember)
                throw new ApiError(403, "forbidden");
            Access.CheckBrainGrant(grant, message.ConversationId, config, reserve: false);
            Budget.CheckSource(message, grant);
            Access.CheckBrainGrant(grant, message.ConversationId, config, reserve: true);
        }
        brainStore.BrainInbox.InsertReceiveBrainMessage(
            message.EventId,
            message.ConversationId,
            message.Text,
            message.Remember,
            Now());
        if (grant == null)
            Attention.PinFocus(message.EventId, message.ConversationId, message.Text);
        writer.AfterCommit(Runs.Wake);
        return Result<BrainReceipt>.Success(
            brainStore.BrainInbox.ReceiveBrainMessage(message.EventId)
            .Select(Receipt).Single());
    }
}
