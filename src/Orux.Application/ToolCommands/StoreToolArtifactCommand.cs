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
    DispatchTables dispatchTables,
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
        dispatchTables.ToolArtifacts.DeleteStoreToolArtifact(now);
        if (size > 131072 || Convert.ToInt64(
            dispatchTables.ToolArtifacts.ReadStoreToolArtifactCoalesce(root)) + size > 524288 ||
            Convert.ToInt64(
                dispatchTables.ToolArtifacts.ReadStoreToolArtifact()) + size > 4194304)
            throw new InvalidOperationException("artifact_quota");
        if (dispatchTables.ToolArtifacts.InsertStoreToolArtifact(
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
