using System.Text;
using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;
using Orux.Core;

namespace Orux.Hosting;

// Imported keys keep their original semantics until the last pinned session using them is retired.
internal static class LegacyEnvironment
{
    internal static readonly HashSet<string> Settings = new(StringComparer.Ordinal)
    {
        "ORUX_PROVIDER",
        "ORUX_MODEL",
        "ORUX_REVIEW_MODEL",
        "ORUX_MODEL_PROFILES",
        "ORUX_QUALIFIED_MODELS",
        "ORUX_OLLAMA_PORT",
        "ORUX_PROFILES",
        "ORUX_LIMITS",
        "ORUX_INVOCATION_LIMITS",
        "ORUX_EXAMPLE_WORKFLOWS",
        "ORUX_WORKFLOWS",
        "ORUX_SKILLS",
        "ORUX_PORT",
        "ORUX_EXECUTION_SLOTS",
        "ORUX_DEFAULT_WORKFLOW",
        "ORUX_CALLABLES",
        "ORUX_COMMANDS",
        "ORUX_EXTERNAL_CONTRACT",
        "ORUX_DATABASE_MIB",
        "ORUX_NETWORK",
        "ORUX_NETWORK_TARGETS",
        "ORUX_WORKSPACE_TOOLS",
        "ORUX_WORKFLOW_CACHE_ENTRIES",
        "ORUX_EVENT_SOURCE",
        "OTEL_EXPORTER_OTLP_ENDPOINT",
    };

    internal static void Import(string file, InstallPaths paths, ICredentialStore store)
    {
        // Environment files may contain secrets. Read assignments without executing shell code.
        if (!PrivateFiles.Check(file))
            throw new InvalidDataException("Missing environment file.");
        var root = new TomlTable { ["schema_version"] = 1L };
        var legacy = new TomlTable();
        var references = new TomlTable();
        var secrets = new Dictionary<string, string>();
        foreach ((string key, string value) in Assignments(file))
            ImportSetting(key, value, paths, legacy, references, secrets);
        if (!secrets.TryGetValue("server.runner", out string? runner)
            || !secrets.TryGetValue("server.operator", out string? op)
            || !ValidTokens(runner, op))
        {
            throw new InvalidDataException(
                "Include the existing distinct runner and operator tokens "
                    + "in the protected import file."
            );
        }
        if (legacy.Count > 0)
            root["legacy"] = legacy;
        if (references.Count > 0)
            root["legacy_credentials"] = references;
        string content = Toml.FromModel(root);
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".config.lock"));
        if (PrivateFiles.Check(paths.Config) && File.ReadAllText(paths.Config) != content)
            throw new InvalidDataException(
                "Import into a fresh configuration directory before setup."
            );
        store.Change(
            map =>
            {
                foreach ((string key, string value) in secrets)
                {
                    if (map.TryGetValue(key, out string? existing) && existing != value)
                        throw new InvalidDataException(
                            "Existing credentials conflict with import."
                        );
                    map[key] = value;
                }
            }
        );
        PrivateFiles.Write(paths.Config, Encoding.UTF8.GetBytes(content));
        PrivateFiles.Write(
            Path.Combine(paths.ConfigDir, "runner.token"),
            Encoding.UTF8.GetBytes(runner)
        );
    }

    private static bool ValidTokens(string runner, string op) =>
        runner != op && runner.Length is >= 32 and <= 256 && op.Length is >= 32 and <= 256;

    private static IEnumerable<(string Key, string Value)> Assignments(string file)
    {
        var seen = new HashSet<string>();
        foreach (string line in Encoding.UTF8.GetString(Skills.ReadFile(file, 65536)).Split('\n'))
        {
            string assignment = line.Trim();
            if (assignment.Length == 0 || assignment.StartsWith('#'))
                continue;
            int split = assignment.IndexOf('=');
            if (split <= 0)
                throw new InvalidDataException("Expected literal KEY=value assignments.");
            string key = assignment[..split];
            string value = assignment[(split + 1)..];
            if (!Regex.IsMatch(key, "^[A-Z][A-Z0-9_]{0,63}$")
                || !seen.Add(key)
                || value.IndexOfAny(['$', '`', '\\']) >= 0)
                throw new InvalidDataException(
                    "Unsupported environment assignment. Expand it manually before importing."
                );
            if (value.Length >= 2 && value[0] is '\'' or '"' && value[^1] == value[0])
                value = value[1..^1];
            yield return (key, value);
        }
    }

    private static void ImportSetting(
        string key,
        string value,
        InstallPaths paths,
        TomlTable legacy,
        TomlTable references,
        Dictionary<string, string> secrets
    )
    {
        switch (key)
        {
            case "ORUX_STATE":
                {
                    if (Path.GetFullPath(value) != paths.Data)
                        throw new InvalidDataException(
                            "Set ORUX_STATE to the existing database directory " +
                            "before importing."
                        );
                    break;
                }
            case var _ when Settings.Contains(key):
                legacy[key] = value;
                break;
            case "ORUX_OPERATOR_TOKEN" or "ORUX_RUNNER_TOKEN":
                string role = key == "ORUX_RUNNER_TOKEN" ? "runner" : "operator";
                secrets["server." + role] = value;
                break;
            case var _ when IsSecretVariable(key):
                {
                    references[key] = key;
                    secrets["legacy." + key] = value;
                    break;
                }
            default:
                throw new InvalidDataException(
                    $"Unsupported setting {key}. Migrate it explicitly."
                );
        }
    }

    private static bool SecretSuffix(string name) =>
        name.EndsWith("_TOKEN") || name.EndsWith("_KEY") || name.EndsWith("_SECRET");

    internal static bool IsSecretVariable(string name) =>
        Regex.IsMatch(name, "^[A-Z][A-Z0-9_]{0,63}$") &&
        SecretSuffix(name) &&
        name is not ("ORUX_OPERATOR_TOKEN" or "ORUX_RUNNER_TOKEN");
}
