using System.Text.Json;

namespace Orux.Application.Ports;

/// <summary>A text or structured part of a prompt or model response.</summary>
/// <param name="Role">The role associated with the part.</param>
/// <param name="Text">The text of the part.</param>
/// <param name="Data">Optional structured content associated with the text.</param>
public sealed record PromptPart(string Role, string Text, JsonElement? Data = null);
