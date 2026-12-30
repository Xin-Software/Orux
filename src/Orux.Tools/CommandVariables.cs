using Orux.Application.Resources;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Orux.Tools;

/// <summary>Stores a command variable and its output masking preference.</summary>
public sealed record CommandVariable(string Value, bool Sensitive);

/// <summary>Manages the variables supplied to commands in one registered environment.</summary>
public static class CommandVariables
{
    /// <summary>Limits the space reserved for variables in the launcher request.</summary>
    public const int MaximumBytes = 16384;

    /// <summary>Returns the private variable file for this environment.</summary>
    public static string FilePath(string state, string environment)
    {
        if (!WorkspaceTools.ValidName(environment))
            throw new InvalidDataException("Invalid environment identifier.");
        return Path.Combine(state, $"environment-{environment}.variables.json");
    }

    /// <summary>Loads the latest command variables and protects the launcher settings.</summary>
    public static Dictionary<string, CommandVariable> Read(string state, string environment)
    {
        string path = FilePath(state, environment);
        if (!File.Exists(path))
            return [];
        Dictionary<string, CommandVariable> values =
            JsonSerializer.Deserialize<Dictionary<string, CommandVariable>>(
                Skills.ReadFile(path, MaximumBytes))
                    ?? throw new InvalidDataException("Invalid environment variable file.");
        foreach ((string name, CommandVariable variable) in values)
            Validate(name, variable?.Value);
        return values;
    }

    private static readonly HashSet<string> Reserved =
    [
        "HOME", "PATH", "TEMP", "TMP", "TMPDIR", "LANG", "SYSTEMROOT", "USERPROFILE",
        "ENV", "SHELLOPTS", "IFS", "PWD", "OLDPWD", "SHELL", "PS4", "CDPATH", "GLOBIGNORE",
    ];

    private static readonly string[] Prefixes = ["ORUX_", "PYTHON", "LD_", "BASH"];

    /// <summary>Rejects invalid names and overrides of the sandbox runtime.</summary>
    public static void Validate(string name, string? value)
    {
        if (
            !Regex.IsMatch(name, @"\A[A-Z_][A-Z0-9_]{0,127}\z")
            || Reserved.Contains(name)
            || Prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
        )
            throw new InvalidDataException("Invalid or reserved environment variable name.");
        if (value == null || value.Contains('\0'))
            throw new InvalidDataException("Invalid environment variable value.");
    }
}

internal sealed class CommandEnvironment
{
    private ProtectedValues? masking;
    internal string? Token { private get; set; }

    internal async Task<Dictionary<string, string>> Load(
        string? state,
        Sandbox environment,
        bool shell,
        ShellPreview? preview,
        CancellationToken cancellation)
    {
        if (state == null)
            return [];
        try
        {
            Dictionary<string, CommandVariable> variables =
                CommandVariables.Read(state, environment.Id);
            if (shell && Token != null)
                variables["ORUX_TOKEN"] = new(Token, true);
            if (shell && environment.InheritGitHubAuth)
                variables["GH_TOKEN"] = new(await GitHubAuthentication.Read(cancellation), true);
            // Mask longer tokens before any prefixes they share with shorter ones.
            foreach (CommandVariable variable in variables.Values
                .Where(v => v.Sensitive)
                .OrderByDescending(v => v.Value.Length))
            {
                masking ??= new();
                masking.Register(variable.Value);
            }
            if (masking != null)
                preview?.Protect(masking);
            return variables.ToDictionary(pair => pair.Key, pair => pair.Value.Value);
        }
        catch (Exception e) when (e is IOException or InvalidDataException
            or UnauthorizedAccessException or JsonException)
        {
            throw new SandboxFailure("environment_variables_unavailable");
        }
    }

    internal ProcessObservation Redact(ProcessObservation result) => masking == null
        ? result : result with
        {
            Stdout = masking.Redact(result.Stdout),
            Stderr = masking.Redact(result.Stderr),
        };

    internal string RedactJson(string json, Func<string, JsonDocument> readOutput)
    {
        if (masking == null)
            return json;
        // Validate before masking can change a scalar's type. The caller checks the result too.
        using JsonDocument document = readOutput(json);
        return JsonSerializer.Serialize(masking.Redact(document.RootElement));
    }
}
