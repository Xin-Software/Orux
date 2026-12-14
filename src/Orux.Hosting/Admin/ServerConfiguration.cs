using System.Text;
using Tomlyn;
using Tomlyn.Model;
using Orux.Core;
using Orux.Workflows;
using Tomlyn.Syntax;

namespace Orux.Hosting;

internal sealed class InstallPaths
{
    internal static string Xdg(
        string key,
        string fallback
    ) => Path.Combine(
        Environment.GetEnvironmentVariable(
        key
    ) ?? Path.Combine(
        Environment.GetFolderPath(
        Environment.SpecialFolder.UserProfile
    ),
        fallback
    ),
        "orux"
    );
    internal string ConfigDir { get; } = Xdg("XDG_CONFIG_HOME", ".config");
    internal string Data { get; } = Path.GetFullPath(
        Environment.GetEnvironmentVariable(
        "ORUX_STATE"
    ) ?? Xdg(
        "XDG_DATA_HOME",
        ".local/share"
    )
    );
    internal string Config => Path.Combine(ConfigDir, "config.toml");
    internal FileCredentials Store => new(ConfigDir);
    internal void Prepare()
    {
        foreach (string path in new[] { ConfigDir, Data, Path.Combine(
            Data,
            "skills"
        ), Path.Combine(
            Data,
            "workflows"
        ), Path.Combine(
            Data,
            "workspaces"
        ) })
            PrivateFiles.DirectoryAt(path);
        if (ConfigDir.StartsWith(
            "/usr/",
            StringComparison.Ordinal
        ) || ConfigDir == Data || ConfigDir.StartsWith(
            Data + "/",
            StringComparison.Ordinal
        ) || Data.StartsWith(
            ConfigDir + "/",
            StringComparison.Ordinal
        ))
            throw new InvalidDataException(
                "Configuration and execution storage must use separate directories."
            );
    }
}

internal static class ServerConfiguration
{
    internal const string Initial = "schema_version = 1\n";
    private static readonly Dictionary<string, ModuleSetting> Fields = new()
    {
        ["server.host"] = new("ORUX_HOST", "string", "Loopback listener", ["127.0.0.1"]),
        ["updates.channel"] = new("Updates:Channel", "string", "Release channel", ["stable"]),
        ["events.source"] = new("ORUX_EVENT_SOURCE", "string", "Event source identity"),
        [
            "events.signing_credential"
        ] = new(
            "ORUX_EVENT_SECRET",
            "credential",
            "Current signing credential"
        ),
        [
            "events.previous_signing_credential"
        ] = new(
            "ORUX_PREVIOUS_EVENT_SECRET",
            "credential",
            "Previous signing credential"
        ),
        [
            "events.token_credential"
        ] = new(
            "ORUX_EVENT_TOKEN",
            "credential",
            "Event submission credential"
        ),
        ["server.port"] = new("ORUX_PORT", "integer", "Loopback listener"),
        ["execution.slots"] = new("ORUX_EXECUTION_SLOTS", "integer", "Concurrent root executions"),
        [
            "storage.database_limit_mib"
        ] = new(
            "ORUX_DATABASE_MIB",
            "integer",
            "Application database ceiling"
        ),
        [
            "workflows.cache_entries"
        ] = new(
            "ORUX_WORKFLOW_CACHE_ENTRIES",
            "integer",
            "Resident workflow bodies"
        ),
        ["workflows.default"] = new("ORUX_DEFAULT_WORKFLOW", "string", "Default workflow"),
        ["workflows.callables"] = new("ORUX_CALLABLES", "string", "Callable contracts"),
        [
            "evidence.capture"
        ] = new(
            "ORUX_CAPTURE_EVIDENCE",
            "boolean",
            "Capture optional execution payload evidence",
            DefaultValue: "true"
        ),
        [
            "logging.engine_history"
        ] = new(
            "ORUX_ENGINE_DIAGNOSTICS",
            "boolean",
            "Persist optional Elsa diagnostic history",
            DefaultValue: "false"
        ),
        [
            "logging.level"
        ] = new(
            "ORUX_LOG_LEVEL",
            "string",
            "Minimum log level",
            ["warning", "error", "information"]
        ),
        ["telemetry.endpoint"] = new("OTEL_EXPORTER_OTLP_ENDPOINT", "string", "OTLP receiver"),
        ["limits.max_calls"] = new("Limits:Calls", "integer", "Provider call ceiling"),
        [
            "limits.max_input_tokens"
        ] = new(
            "Limits:CumulativeInput",
            "integer",
            "Input token budget"
        ),
        [
            "limits.max_output_tokens"
        ] = new(
            "Limits:CumulativeOutput",
            "integer",
            "Output token budget"
        ),
        ["limits.max_activities"] = new("Limits:Activities", "integer", "Activity budget"),
        ["limits.max_tool_calls"] = new("Limits:Tools", "integer", "Tool budget"),
        [
            "limits.max_workflow_age_seconds"
        ] = new(
            "Limits:RunAgeSeconds",
            "integer",
            "Execution age ceiling"
        ),
        [
            "limits.reuse_settled_reservations"
        ] = new(
            "Limits:ReuseSettledReservations",
            "boolean",
            "Release unused token reservations after confirmed usage settlement"
        ),
        [
            "limits.provider_timeout_seconds"
        ] = new(
            "Limits:ProviderSeconds",
            "integer",
            "Provider deadline"
        ),
        ["invocation.max_depth"] = new("Invocation:Depth", "integer", "Child depth"),
        ["invocation.max_children"] = new("Invocation:Total", "integer", "Child count"),
        [
            "invocation.max_outstanding"
        ] = new(
            "Invocation:Outstanding",
            "integer",
            "Outstanding children"
        ),
        ["invocation.max_batch"] = new("Invocation:Batch", "integer", "Parallel call limit"),
    };

    internal static Dictionary<string, ModuleSetting> Schema(IReadOnlyList<IOruxModule> modules)
    {
        var schema = new Dictionary<string, ModuleSetting>(Fields);
        foreach (IConfigurableModule module in modules.OfType<IConfigurableModule>())
        {
            schema.Add(
                $"modules.{module.Section}.enabled",
                new(
                $"Modules:{module.Section}:Enabled",
                "boolean",
                "Enable installed module"
            )
            );
            foreach ((string? name, ModuleSetting? field) in module.Settings)
            {
                schema.Add($"modules.{module.Section}.{name}", field);
            }
        }
        return schema;
    }

    internal static Dictionary<string, string?> Load(
        InstallPaths paths,
        IReadOnlyList<IOruxModule> modules,
        ICredentialStore credentials,
        string? file = null
    )
    {
        file ??= paths.Config;
        if (!PrivateFiles.Check(
            file
        ))
            throw new InvalidDataException(
            "Missing config.toml. Run orux setup."
        );
        string text = Encoding.UTF8.GetString(Skills.ReadFile(file, 65536));
        DocumentSyntax parsed = Toml.Parse(text);
        if (parsed.HasErrors)
            throw new InvalidDataException(
            $"Invalid TOML at {parsed.Diagnostics.First().Span.Start}."
        );
        TomlTable root = parsed.ToModel();
        if (!root.TryGetValue(
            "schema_version",
            out object? version
        ) || version is not 1L)
            throw new InvalidDataException(
            "Unsupported or missing schema_version."
        );
        var settings = new Dictionary<string, string?>
        {
            ["Installed"] = "true",
            ["ORUX_STATE"] = paths.Data,
            ["ORUX_SKILLS"] = Path.Combine(paths.Data, "skills"),
            ["ORUX_RUNNER_TOKEN"] = credentials.Find("server.runner"),
            ["ORUX_OPERATOR_TOKEN"] = credentials.Find("server.operator")
        };
        Dictionary<string, ModuleSetting> schema = Schema(modules);
        foreach (ModuleSetting rule in schema.Values)
            if (rule.DefaultValue != null)
                settings[rule.Key] = rule.DefaultValue;
        void Bind(TomlTable table, string prefix)
        {
            foreach ((string? name, object? value) in table)
            {
                string field = prefix + name;
                if (!System.Text.RegularExpressions.Regex.IsMatch(
                    name,
                    "^[a-zA-Z0-9_-]+$"
                ))
                    throw new InvalidDataException(
                    "Invalid TOML field name."
                );
                if (field == "schema_version")
                    continue;
                switch ((field, value))
                {
                    case ("access.runner_grants" or "access.operator_grants", TomlArray grants):
                        {
                            if (grants.Count > 256 || grants.Any(
                                g => g is not string key || key.Length > 192 || !key.Contains(
                                '/'
                            ) || key.Contains(
                                ','
                            )
                            ))
                                throw new InvalidDataException($"Invalid {field} resource list.");
                            settings[field] = string.Join(",", grants);
                            break;
                        }
                    case ("access", TomlTable access):
                        Bind(access, "access.");
                        break;
                    case ("legacy" or "legacy_credentials", TomlTable historic):
                        {
                            foreach ((string? key, object? val) in historic)
                            {
                                if (field == "legacy" && LegacyEnvironment.Settings.Contains(
                                    key
                                ) && val is string literal)
                                    settings[
                                    key
                                ] = literal;
                                else if (field == "legacy_credentials"
                                    && LegacyEnvironment.IsSecretVariable(key)
                                    && val is string alias && alias == key)
                                    settings[
                                        key
                                    ] = credentials.Find(
                                        "legacy." + key
                                    ) ?? throw new InvalidDataException(
                                        $"Missing imported credential {key}."
                                    );
                                else throw new InvalidDataException($"Invalid {field}.{key}.");
                            }
                            break;
                        }
                    case ("providers", TomlTable connections):
                        {
                            if (!modules.Any(
                                m => m is IProviderConfiguration
                            ))
                                throw new InvalidDataException(
                                "Providers require the AI profile."
                            );
                            if (connections.Keys.Distinct(
                                StringComparer.OrdinalIgnoreCase
                            ).Count() != connections.Count)
                                throw new InvalidDataException(
                                "Provider names must also be unique ignoring case."
                            );
                            if (connections.Count > 32)
                                throw new InvalidDataException(
                                "At most 32 provider connections are supported."
                            );
                            foreach ((string? id, object? entry) in connections)
                            {
                                if (!WorkflowDesign.Identifier(
                                    id
                                ) || entry is not TomlTable t || !t.ContainsKey(
                                    "type"
                                ))
                                    throw new InvalidDataException(
                                    "Invalid provider connection."
                                );
                                var values = new Dictionary<string, string>();
                                foreach ((string? key, object? setting) in t)
                                    if (setting is string s &&
                                        key is "type" or "credential" or "base_url")
                                        values.Add(
                                        key,
                                        s
                                    );
                                    else
                                        throw new InvalidDataException(
                                            $"Invalid providers.{id}.{key}."
                                        );
                                string? credential = values.GetValueOrDefault("credential");
                                if (credential != null && !WorkflowDesign.Identifier(
                                    credential
                                ))
                                    throw new InvalidDataException(
                                    $"Invalid providers.{id}.credential."
                                );
                                foreach (KeyValuePair<string, string> pair in values) settings[
                                    $"Connections:{id}:{pair.Key}"
                                ] = pair.Value;
                                if (credential != null)
                                    settings[
                                    $"Connections:{id}:secret"
                                ] = credentials.Find(
                                    "provider." + credential
                                );
                            }
                            break;
                        }
                    case (_, TomlTable nested) when
                        schema.Keys.Any(k => k.StartsWith(field + ".")):
                        Bind(nested, field + ".");
                        break;
                    case (_, { } configured)
                        when schema.TryGetValue(field, out ModuleSetting? rule) &&
                        (rule.Type switch
                        {
                            "integer" => configured is long,
                            "boolean" => configured is bool,
                            _ => configured is string
                        }) &&
                        (rule.Choices == null || rule.Choices.Contains(configured.ToString())):
                        settings[rule.Key] = rule.Type == "credential"
                            ? WorkflowDesign.Identifier((string)configured)
                                ? credentials.Find("resource." + configured)
                                    ?? throw new InvalidDataException(
                                        $"Missing credential for {field}."
                                    )
                                : throw new InvalidDataException(
                                    $"Invalid credential reference at {field}."
                                )
                            : configured.ToString();
                        break;
                    default:
                        {
                            if (!schema.TryGetValue(field, out ModuleSetting? expected))
                                throw new InvalidDataException(
                                    $"Unknown field {field}. See orux config reference."
                                );

                            string choices = expected.Choices == null
                                ? ""
                                : " (" + string.Join(", ", expected.Choices) + ")";
                            throw new InvalidDataException(
                                $"Invalid {field}. Expected {expected.Type}{choices}."
                            );
                        }
                }
            }
        }
        Bind(root, "");
        return settings;
    }
}
