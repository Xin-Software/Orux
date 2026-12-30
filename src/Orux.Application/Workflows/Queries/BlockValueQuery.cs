using System.Text.Json;

namespace Orux.Application.Workflows.Queries;

internal sealed record BlockValueQuery(string Run, string Name)
    : IQuery<string?>;

internal sealed class BlockValueHandler(
    IContextReader contextReader,
    IRunMetadataReader metadata,
    IWorkflowStateReader workflowData,
    Catalog Catalog,
    SessionsReader Sessions)
    : ISyncQueryHandler<BlockValueQuery, string?>
{
    /// <inheritdoc />
    public Result<string?> Handle(BlockValueQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        string name = message.Name;
        if (name == "input")
        {
            if (Catalog.DesignFor(
                metadata.GetVersionById(run))?.Callable is not { } callable)
                return Result<string?>.Success(null);
            string prompt = (string)metadata.GetPromptById(run)!;
            return Result<string?>.Success(
                callable.Input.Type == "string" ? JsonSerializer.Serialize(prompt) : prompt);
        }
        if (
            name.StartsWith("vars.session.", StringComparison.Ordinal)
            && contextReader.HasId(run)
        )
            return Result<string?>.Success(
                contextReader.ReadContext(Sessions.ContextId(run), name));
        return Result<string?>.Success(
            workflowData.ReadBlockValue(run, name));
    }
}
