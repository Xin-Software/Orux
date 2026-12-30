using System.Text.Json;
using Orux.Core;

namespace Orux.Application.ToolExecution;

internal sealed partial class ToolOperations
{
    /// <summary>Stages a one-time approval for the proposed tool call.</summary>
    public void StageToolApproval(
        string run,
        string visit,
        string block,
        Resource tool,
        JsonElement arguments,
        string? operationId = null) => _ = commands.Send<StageToolApprovalCommand, int>(
            new(run, visit, block, tool, arguments, operationId)).Require();

    /// <summary>Consumes a matching approval before running a tool call.</summary>
    public void ConsumeToolApproval(
        string run,
        string call,
        Resource tool,
        JsonElement arguments) => _ = commands.Send<ConsumeToolApprovalCommand, int>(
            new ConsumeToolApprovalCommand(run, call, tool, arguments)).Require();
}
