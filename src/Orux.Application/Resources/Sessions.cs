namespace Orux.Application.Resources;

/// <summary>Describes the runtime and filesystem grants for an environment.</summary>
public sealed record EnvironmentPolicy(
    string Provider,
    string? Workspace,
    string Access,
    string Network = "none",
    string Runtime = "Python 3",
    Dictionary<string, string>? Shared = null,
    int TimeoutSeconds = 30)
{
    /// <summary>Checks the components of a relative shared directory.</summary>
    public static bool ValidLocation(string location) =>
        location.Length <= 256
        && location
            .Split('/')
            .All(
                part =>
                part.Length is > 0 and <= 64
                && !part.EndsWith('.')
                && part.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'));
}

/// <summary>Identifies the environment revision and effective access for a run.</summary>
public sealed record EnvironmentAccess(
    string Session,
    string Environment,
    string Revision,
    string? Workspace,
    bool Write,
    bool PotentiallyModified,
    string? Subdirectory = null)
{
    /// <summary>Gets the network policy for the selected environment revision.</summary>
    public string Network { get; init; } = "none";
}
