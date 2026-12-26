using Orux.Application;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.SqliteRunLifecycle;

namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteToolOperations
{
    internal (string Proposal, string Digest) ToolProposal(
        string run,
        string visit,
        Resource tool,
        JsonElement arguments)
    {
        DemandResource(run, tool.Type, tool.Id);
        ToolDescriptor descriptor = (ToolDescriptor)tool.Capabilities!;
        if (descriptor.Workspace == "environment")
        {
            EnvironmentAccess selected = ResolveEnvironment(run, false);
            string body = JsonSerializer.Serialize(
                new
                {
                    run,
                    visit,
                    tool = tool.Id,
                    tool.Revision,
                    arguments,
                    environment = selected.Environment,
                    environmentRevision = selected.Revision,
                    selected.Workspace,
                    access = AccessMode(selected),
                    selected.Network,
                },
                JsonSerializerOptions.Web);
            return (body, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body))));
        }
        string? workspace =
            descriptor.Workspace == "none"
                ? null
                : SelectedWorkspace(run, descriptor.Workspace == "write");
        string proposal = JsonSerializer.Serialize(
            new
            {
                run,
                visit,
                tool = tool.Id,
                tool.Revision,
                arguments,
                workspace,
                access = descriptor.Workspace,
                descriptor.Network
            },
            JsonSerializerOptions.Web);
        return (proposal, Convert.ToHexStringLower(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(
                    proposal))));
    }

    /// <summary>Stages a one-time approval for the proposed tool call.</summary>
    public void StageToolApproval(
        string run,
        string visit,
        string block,
        Resource tool,
        JsonElement arguments,
        string? operationId = null) => _ = writer.Commands.Send<StageToolApprovalCommand, int>(
            new StageToolApprovalCommand(run, visit, block, tool, arguments, operationId)).Value;

    /// <summary>Consumes a matching approval before running a tool call.</summary>
    public void ConsumeToolApproval(
        string run,
        string call,
        Resource tool,
        JsonElement arguments) => _ = writer.Commands.Send<ConsumeToolApprovalCommand, int>(
            new ConsumeToolApprovalCommand(run, call, tool, arguments)).Value;
}

internal sealed record StageToolApprovalCommand(
    string Run,
    string Visit,
    string Block,
    Resource Tool,
    JsonElement Arguments,
    string? OperationId)
    : ICommand<int>;

internal sealed class StageToolApprovalHandler(
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : CommandHandler<StageToolApprovalCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(StageToolApprovalCommand message)
    {
        string run = message.Run;
        string id = message.OperationId ?? message.Visit;
        (string? proposal, string? digest) = ledger.ToolProposal(
            run,
            id,
            message.Tool,
            message.Arguments);
        writer.Execution.BlockQuestions.InsertStageToolApproval(
            id,
            run,
            message.Block,
            "Approve " + message.Tool.Id + " once?",
            proposal,
            "[\"approve\",\"reject\"]",
            Now(),
            DateTimeOffset.UtcNow.AddHours(
                1).ToString(
                    "O"),
            message.Visit);
        writer.Dispatch.ToolApprovals.InsertStageToolApproval(id, digest);
        writer.Changed(run);
        return 0;
    }
}

internal sealed record ConsumeToolApprovalCommand(
    string Run,
    string Call,
    Resource Tool,
    JsonElement Arguments)
    : ICommand<int>;

internal sealed class ConsumeToolApprovalHandler(
    Catalog Catalog,
    SqliteWriteContext writer,
    SqliteToolOperations ledger)
    : CommandHandler<ConsumeToolApprovalCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ConsumeToolApprovalCommand message)
    {
        string run = message.Run;
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            throw new InvalidOperationException("tool_approval_required");
        string id = ToolInvocationScope.ApprovalId ?? block.Value.Visit;
        (string _, string? digest) = ledger.ToolProposal(run, id, message.Tool, message.Arguments);
        if (!ledger.OperationAdmitted(
            run) || writer.Dispatch.ToolApprovals.UpdateConsumeToolApproval(
                            message.Call,
                            digest,
                            id,
                            run,
                            Now(),
                            block.Value.Visit) != 1)
            throw new InvalidOperationException("tool_approval_required");
        writer.Changed(run);
        return 0;
    }
}
