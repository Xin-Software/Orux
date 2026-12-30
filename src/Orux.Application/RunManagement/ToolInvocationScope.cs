namespace Orux.Application.RunManagement;

// Correlation only, never an admission or resource capability. The owner selects this
// from a settled model response before dispatching a governed tool operation.
/// <summary>Correlates the current tool call with its approval.</summary>
public sealed class ToolInvocationScope(string? approvalId) : IDisposable
{
    private static readonly AsyncLocal<string?> current = new();
    private readonly string? prior = Set(approvalId);
    private static string? Set(string? value)
    {
        string? previous = current.Value;
        current.Value = value;
        return previous;
    }
    /// <summary>Gets the approval identifier.</summary>
    public static string? ApprovalId => current.Value;
    /// <inheritdoc />
    public void Dispose() => current.Value = prior;
}
