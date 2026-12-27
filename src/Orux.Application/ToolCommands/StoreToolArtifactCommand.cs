using Orux.Core;
using System.Text;

namespace Orux.Application.ToolCommands;

internal sealed record StoreToolArtifactCommand(
    string Run,
    string Call,
    string Text)
    : ICommand<string>;

internal sealed class StoreToolArtifactHandler(
    Catalog Catalog,
    IDispatchStore dispatchStore,
    LedgerStorage writer)
    : ICommandHandler<StoreToolArtifactCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(StoreToolArtifactCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        string text = message.Text;
        Catalog.Secrets.Reject(text);
        int size = Encoding.UTF8.GetByteCount(text);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string root = writer.BudgetRoot(run);
        dispatchStore.DeleteStoreToolArtifact(now);
        if (size > 131072 || Convert.ToInt64(
            dispatchStore.ReadStoreToolArtifactCoalesce(root)) + size > 524288 ||
            Convert.ToInt64(
                dispatchStore.ReadStoreToolArtifact()) + size > 4194304)
            throw new InvalidOperationException("artifact_quota");
        if (dispatchStore.InsertStoreToolArtifact(
                message.Call,
                run,
                root,
                now + 86400,
                text,
                size) != 1)
            throw new InvalidOperationException(
                    "unknown_tool_call");
        writer.Changed(run);
        return Result<string>.Success(message.Call);
    }
}
