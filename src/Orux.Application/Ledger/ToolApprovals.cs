using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed partial class LedgerToolOperations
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
