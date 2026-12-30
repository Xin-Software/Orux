using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.ToolExecution;

internal sealed class ToolProposals(
    ResourceAccessReader resources,
    WorkspaceAccessReader workspaces,
    EnvironmentSelection environmentSelection)
{
    internal (string Proposal, string Digest) ToolProposal(
        string run,
        string visit,
        Resource tool,
        JsonElement arguments)
    {
        _ = resources.Read(new(run, tool.Type, tool.Id));
        ToolDescriptor descriptor = (ToolDescriptor)tool.Capabilities!;
        if (descriptor.Workspace == "environment")
        {
            EnvironmentAccess selected = environmentSelection.ResolveEnvironment(run, false);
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
                : workspaces.Read(new(run, descriptor.Workspace == "write"));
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
}
