using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.RunCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class ToolCommands
{
    private (string Proposal, string Digest) ToolProposal(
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
        string? operationId = null) => writer.Write(
            () =>
    {
        string id = operationId ?? visit;
        (string? proposal, string? digest) = ToolProposal(run, id, tool, arguments);
        writer.Execution.BlockQuestions.InsertStageToolApproval(
            id,
            run,
            block,
            "Approve " + tool.Id + " once?",
            proposal,
            "[\"approve\",\"reject\"]",
            Now(),
            DateTimeOffset.UtcNow.AddHours(
                1).ToString(
                    "O"),
            visit);
        writer.Dispatch.ToolApprovals.InsertStageToolApproval(id, digest);
        writer.Changed(run);
        return 0;
    });

    /// <summary>Consumes a matching approval before running a tool call.</summary>
    public void ConsumeToolApproval(
        string run,
        string call,
        Resource tool,
        JsonElement arguments) => writer.Write(
            () =>
    {
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            throw new InvalidOperationException("tool_approval_required");
        string id = ToolInvocationScope.ApprovalId ?? block.Value.Visit;
        (string _, string? digest) = ToolProposal(run, id, tool, arguments);
        if (!OperationAdmitted(run) || writer.Dispatch.ToolApprovals.UpdateConsumeToolApproval(
                            call,
                            digest,
                            id,
                            run,
                            Now(),
                            block.Value.Visit) != 1)
            throw new InvalidOperationException("tool_approval_required");
        writer.Changed(run);
        return 0;
    });
}
