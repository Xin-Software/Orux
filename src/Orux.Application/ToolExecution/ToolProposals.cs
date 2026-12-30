using Orux.Core;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using static Orux.Application.ToolExecution.ToolOperations;

namespace Orux.Application.ToolExecution;

internal sealed class ToolProposals(
    IQueryBus queries,
    EnvironmentSelection environmentSelection)
{
    internal (string Proposal, string Digest) ToolProposal(
        string run,
        string visit,
        Resource tool,
        JsonElement arguments)
    {
        _ = queries.Get<DemandResourceQuery, Unit>(
            new(run, tool.Type, tool.Id)).Require();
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
                : queries.Get<SelectedWorkspaceQuery, string>(
                    new(run, descriptor.Workspace == "write")).Require();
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
