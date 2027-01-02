namespace Orux.Application.ToolExecution;

internal sealed partial class ToolOperations
{
    /// <summary>Stores tool output as an artifact associated with the local call.</summary>
    public string StoreToolArtifact(string run, string call, string text) =>
        commands.Send<StoreToolArtifactCommand, string>(
            new StoreToolArtifactCommand(run, call, text)).Require();

    /// <summary>Reads a bounded slice of a tool artifact.</summary>
    public string ReadToolArtifact(string run, string id, int offset) =>
        queries.Get<ReadToolArtifactQuery, string>(
            new ReadToolArtifactQuery(run, id, offset)).Require();
}
