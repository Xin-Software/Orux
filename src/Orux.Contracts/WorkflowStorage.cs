using System.Text.Json;

namespace Orux.Contracts;

/// <summary>A saved, editable workflow design.</summary>
/// <param name="Id">The workflow identifier.</param>
/// <param name="Revision">The draft revision.</param>
/// <param name="Basis">The version on which the draft is based, if any.</param>
/// <param name="Design">The draft design document.</param>
public sealed record WorkflowDraft(string Id, long Revision, string? Basis, JsonElement Design);

/// <summary>Locates a versioned workflow file.</summary>
/// <param name="Id">The workflow identifier.</param>
/// <param name="Version">The workflow version.</param>
/// <param name="Path">The workflow file path.</param>
public sealed record WorkflowFileReference(string Id, string Version, string Path);

/// <summary>Contains a versioned workflow definition read from disk.</summary>
/// <param name="Id">The workflow identifier.</param>
/// <param name="Version">The workflow version.</param>
/// <param name="Body">The workflow definition text.</param>
/// <param name="Path">The workflow file path.</param>
public sealed record DefinitionFile(string Id, string Version, string Body, string Path);
