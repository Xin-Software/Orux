using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Orux.Core;
using Orux.Workflows;
using Tomlyn.Model;
using static Orux.Hosting.Administration;

namespace Orux.Hosting;

internal static partial class Administration
{
    internal static async Task<int> Execute(string[] args, IReadOnlyList<IOruxModule> modules)
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException();
        var paths = new InstallPaths();
        FileCredentials store = paths.Store;
        try
        {
            if (args.FirstOrDefault() == "types")
                return TypeAdministration.Command(paths.Data, args);
            if (args.FirstOrDefault() == "environment" || args is ["workspace", "register", ..])
                return EnvironmentCommand(paths, args);
            if (args is ["workspace", "create", var workspace])
                return ToolAdministration.CreateWorkspace(paths, workspace);
            if (args.FirstOrDefault() == "tools" && args.ElementAtOrDefault(1) != "test")
                return ToolAdministration.ManageTools(paths, args);
            return await new InstallationCommands(paths, modules, store).Run(args);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Console.Error.WriteLine(
                e switch
                {
                    InvalidDataException or IOException or UnauthorizedAccessException => e.Message,
                    HttpRequestException => "The service request failed. Run orux status and check "
                        + "your connection name and credentials.",
                    OperationCanceledException =>
                        "The service took too long to respond. Run orux doctor.",
                    _ => "Command failed. Run orux doctor and inspect orux logs.",
                }
            );
            return 1;
        }
    }

    internal static HashSet<string> ApplyEnvironment(Dictionary<string, string?> values)
    {
        var overridden = new HashSet<string>();
        // Preserve explicit deployment overrides, including opted-in historical aliases.
        foreach (
            string key in values
                .Keys.Concat(LegacyEnvironment.Settings)
                .Concat(
                    [
                    "ORUX_LOG_LEVEL",
                    "ORUX_EVENT_SECRET",
                    "ORUX_EVENT_TOKEN",
                    "ORUX_PREVIOUS_EVENT_SECRET",
                    "OPENAI_API_KEY",
                ]
                )
                .Distinct()
                .ToArray()
        )
            if (
                (
                    key.StartsWith("ORUX_")
                    || LegacyEnvironment.Settings.Contains(key)
                    || LegacyEnvironment.IsSecretVariable(key)
                ) && Environment.GetEnvironmentVariable(key) is { } value
            )
            {
                values[key] = value;
                overridden.Add(key);
            }
        return overridden;
    }

    internal static string Validate(IConfiguration config, IReadOnlyList<IOruxModule> modules)
    {
        foreach (
            IConfigurableModule? module in modules
                .OfType<IConfigurableModule>()
                .Where(m => config.GetValue($"Modules:{m.Section}:Enabled", true))
        )
            module.ValidateConfiguration(config);
        foreach (IProviderConfiguration provider in modules.OfType<IProviderConfiguration>())
            provider.ValidateConnections(config);
        int Number(string key, int fallback, int min, int max)
        {
            if (config[key] == null)
                return fallback;
            if (int.TryParse(config[key], out int n) && n >= min && n <= max)
                return n;
            throw new InvalidDataException($"Invalid {key} (expected {min}–{max}).");
        }
        string address = $"http://127.0.0.1:{Number("ORUX_PORT", 7331, 1, 65535)}";
        Number("ORUX_EXECUTION_SLOTS", 1, 1, 8);
        Number("ORUX_WORKFLOW_CACHE_ENTRIES", 16, 1, 256);
        Number("ORUX_DATABASE_MIB", 512, 1, 16384);
        Capacity.Load(key => config[key]);
        ExecutionLimits.Validate(config.GetSection("Limits").Get<ExecutionLimits>() ?? new());
        InvocationLimits.Validate(config.GetSection("Invocation").Get<InvocationLimits>() ?? new());
        string? runner = config["ORUX_RUNNER_TOKEN"];
        string? op = config["ORUX_OPERATOR_TOKEN"];
        if (
            runner is not { Length: >= 32 and <= 256 }
            || op is not { Length: >= 32 and <= 256 }
            || runner == op
        )
            throw new InvalidDataException(
                "Missing or invalid server credentials. Run orux setup."
            );
        return address;
    }
}

file sealed class InstallationCommands(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    FileCredentials store
)
{
    internal async Task<int> Run(string[] args)
    {
        if (args is ["config", "migrate-env", var environmentFile])
        {
            paths.Prepare();
            LegacyEnvironment.Import(Path.GetFullPath(environmentFile), paths, store);
            Console.WriteLine(
                "Environment imported. Review config.toml and run config validate "
                    + "before starting the service."
            );
            return 0;
        }
        if (args is ["setup"] or ["setup", "--non-interactive"])
            return await Setup(args);
        if (args is ["config", "path"])
        {
            Console.WriteLine(paths.Config);
            return 0;
        }
        if (args is ["config", "reference"])
            return Reference();
        if (args is ["upgrade-preflight"])
            return Preflight();
        if (args is ["status"] or ["status", "--json"])
            return await ServiceStatus.Status(paths, modules, args.Length > 1);
        if (args is ["doctor"])
            return await ServiceDiagnostics.Diagnose(paths, modules);
        paths.Prepare();
        return await new ConfigurationCommands(paths, modules, store).Run(args);
    }

    private async Task<int> Setup(string[] args)
    {
        paths.Prepare();
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".setup.lock"));
        if (!PrivateFiles.Check(paths.Config))
            Initialize();
        store.Change(
            map =>
            {
                foreach (string key in new[] { "server.runner", "server.operator" })
                    if (!map.ContainsKey(key))
                        map.Add(key, FileCredentials.NewToken());
            }
        );
        string client = Path.Combine(paths.ConfigDir, "runner.token");
        string runner = store.Find("server.runner")!;
        if (!PrivateFiles.Check(client) || File.ReadAllText(client) != runner)
            PrivateFiles.Write(client, Encoding.UTF8.GetBytes(runner));
        Console.WriteLine(
            $"Configuration ready in {paths.ConfigDir}. Run orux start "
                + "(or orux run in the foreground). Open orux-web on your workstation."
        );
        if (
            args.Length == 1
            && !Console.IsInputRedirected
            && modules.Any(m => m is IProviderConfiguration)
        )
            return await SetupProvider();
        return 0;
    }

    private void Initialize()
    {
        string sample = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "../examples/workflows/approve-request.json")
        );
        string workflows = Path.Combine(paths.Data, "workflows");
        if (
            File.Exists(sample)
            && !File.Exists(Path.Combine(paths.Data, "orux.db"))
            && !Directory.EnumerateFileSystemEntries(workflows).Any()
        )
            PrivateFiles.Write(
                Path.Combine(workflows, "approve-request.json"),
                Skills.ReadFile(sample, 16384)
            );
        PrivateFiles.Write(paths.Config, Encoding.UTF8.GetBytes(ServerConfiguration.Initial));
    }

    private async Task<int> SetupProvider()
    {
        IConfigurationRoot cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(ServerConfiguration.Load(paths, modules, store))
            .Build();
        ProviderSetup[] types = modules
            .OfType<IProviderConfiguration>()
            .SelectMany(m => m.DescribeProviders(cfg))
            .ToArray();
        string type = Prompt(
            $"Provider ({string.Join(
            ", ",
            types.Select(
            t => t.Type
        )
        )}, skip)",
            "skip"
        );
        if (type == "skip")
            return 0;
        ProviderSetup adapter =
            types.SingleOrDefault(t => t.Type == type)
            ?? throw new InvalidDataException("Unknown provider type.");
        string connectionName = Prompt("Connection name", type);
        string endpoint = Prompt("Service endpoint", adapter.Endpoint.ToString());
        if (await Execute(["provider", "add", connectionName, type, endpoint], modules) != 0)
            return 1;
        if (
            adapter.UsesApiKey
            && Prompt("Store an API key now? y/N", "n")
                .Equals("y", StringComparison.OrdinalIgnoreCase)
        )
            if (await Execute(["auth", "login", connectionName], modules) != 0)
                return 1;
        if (
            Prompt("Test connection using model discovery? y/N", "n")
                .Equals("y", StringComparison.OrdinalIgnoreCase)
        )
            return await Execute(["provider", "test", connectionName], modules);
        return 0;
    }

    private int Reference()
    {
        foreach ((string? name, ModuleSetting? rule) in ServerConfiguration.Schema(modules))
        {
            string choices =
                rule.Choices == null ? "" : " (" + string.Join(", ", rule.Choices) + ")";
            Console.WriteLine($"# {rule.Description} · {rule.Type}{choices}");
            string? setting = Default(name, rule);
            string literal = setting switch
            {
                null => "(optional)",
                _ when rule.Type == "string" => JsonSerializer.Serialize(setting),
                _ => setting,
            };
            Console.WriteLine($"# {name} = {literal}");
        }
        Console.WriteLine(
            "# providers.NAME: configure a named connection with orux provider add.\n"
                + "# access.runner_grants and access.operator_grants: arrays of resource keys."
        );
        return 0;
    }

    private int Preflight()
    {
        if (
            File.Exists(Path.Combine(paths.Data, "orux.db"))
            != File.Exists(Path.Combine(paths.Data, "elsa.db"))
        )
            throw new InvalidDataException(
                "Incomplete database pair. Restore both databases from a consistent backup."
            );
        foreach (string name in new[] { "orux.db", "elsa.db" })
            if (File.Exists(Path.Combine(paths.Data, name)))
                ServiceDiagnostics.CheckDatabase(Path.Combine(paths.Data, name));
        return 0;
    }

    internal static string? Default(string name, ModuleSetting rule)
    {
        var defaults = new Dictionary<string, string?>
        {
            ["ORUX_PORT"] = "7331",
            ["ORUX_HOST"] = "127.0.0.1",
            ["ORUX_EXECUTION_SLOTS"] = "1",
            ["ORUX_DATABASE_MIB"] = "512",
            ["ORUX_WORKFLOW_CACHE_ENTRIES"] = "16",
            ["Updates:Channel"] = "stable",
            ["ORUX_LOG_LEVEL"] = "warning",
        };
        string? def = rule.DefaultValue ?? defaults.GetValueOrDefault(rule.Key);
        if (rule.Key.StartsWith("Limits:"))
            def = typeof(ExecutionLimits)
                .GetProperty(rule.Key[7..])
                ?.GetValue(new ExecutionLimits())
                ?.ToString();
        if (rule.Key.StartsWith("Invocation:"))
            def = typeof(InvocationLimits)
                .GetProperty(rule.Key[11..])
                ?.GetValue(new InvocationLimits())
                ?.ToString();
        if (name.StartsWith("modules.") && name.EndsWith(".enabled"))
            def = "true";
        return def;
    }
}

file sealed class ConfigurationCommands(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    FileCredentials store
)
{
    internal async Task<int> Run(string[] args)
    {
        if (args is ["auth", "set", _] or ["auth", "set", _, "--stdin"])
            return AuthenticationCommands.Set(args, store);
        if (args is ["config", "edit"] or ["config", "edit", "--resume", _])
            return await Edit(args);
        if (args is ["config", "set", var field, var raw])
            return Set(field, raw);
        Dictionary<string, string?> values = ServerConfiguration.Load(paths, modules, store);
        HashSet<string> overridden = ApplyEnvironment(values);
        if (args is ["run", "--port", var port])
            values["ORUX_PORT"] = port;
        IConfigurationRoot config = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
        string address = Validate(config, modules);
        var configured = new ConfiguredCommands(
            paths,
            modules,
            store,
            config,
            values,
            overridden,
            address
        );
        return await configured.Run(args);
    }

    private async Task<int> Edit(string[] args)
    {
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".config.lock"));
        if (!PrivateFiles.Check(paths.Config))
            throw new InvalidDataException("Run orux setup first.");
        string candidate = Path.Combine(paths.ConfigDir, $".edit-{Guid.NewGuid():N}.toml");
        if (args.Length == 4)
        {
            if (
                !System.Text.RegularExpressions.Regex.IsMatch(
                    args[3],
                    @"^\.edit-[0-9a-f]{32}\.toml$"
                )
            )
                throw new InvalidDataException("Invalid draft name.");
            candidate = Path.Combine(paths.ConfigDir, args[3]);
            if (!PrivateFiles.Check(candidate))
                throw new InvalidDataException("Draft missing.");
        }
        else
            PrivateFiles.Write(candidate, Skills.ReadFile(paths.Config, 65536));
        Console.WriteLine(
            $"Draft: {candidate}. To resume: orux config edit --resume {Path.GetFileName(
            candidate
        )}"
        );
        var info = new System.Diagnostics.ProcessStartInfo(
            Environment.GetEnvironmentVariable("EDITOR") ?? "vi"
        )
        {
            UseShellExecute = false,
        };
        info.ArgumentList.Add(candidate);
        using Process editor = System.Diagnostics.Process.Start(info)!;
        await editor.WaitForExitAsync();
        if (editor.ExitCode != 0)
            return editor.ExitCode;
        Dictionary<string, string?> proposed = ServerConfiguration.Load(
            paths,
            modules,
            store,
            candidate
        );
        Validate(new ConfigurationBuilder().AddInMemoryCollection(proposed).Build(), modules);
        PrivateFiles.Write(paths.Config, Skills.ReadFile(candidate, 65536));
        Console.WriteLine("Configuration saved. Restart the service to apply.");

        File.Delete(candidate);
        return 0;
    }

    private int Set(string field, string raw)
    {
        if (!ServerConfiguration.Schema(modules).TryGetValue(field, out ModuleSetting? rule))
            throw new InvalidDataException("Unknown setting. See orux config reference.");
        string[] parts = field.Split('.');
        EditTable(
            paths,
            modules,
            root =>
            {
                TomlTable section = root;
                foreach (string part in parts[..^1])
                    section = Section(section, part);
                section[parts[^1]] = rule.Type switch
                {
                    "integer" when long.TryParse(raw, out long n) => n,
                    "boolean" when bool.TryParse(raw, out bool flag) => flag,
                    "integer" or "boolean" => throw new InvalidDataException(
                        $"{field} expects {rule.Type}."
                    ),
                    _ => raw,
                };
            }
        );
        return 0;
    }
}

file sealed class ConfiguredCommands(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    FileCredentials store,
    IConfiguration config,
    Dictionary<string, string?> values,
    HashSet<string> overridden,
    string address
)
{
    internal async Task<int> Run(string[] args)
    {
        if (
            args
            is ["tools", "test", _, "--stdin"]
                or ["tools", "test", _, "--stdin", "--workspace" or "--environment", _]
        )
            return await ToolAdministration.TestTool(
                address,
                config["ORUX_OPERATOR_TOKEN"]!,
                args[2],
                args.Length == 6 ? args[5] : null,
                args.Length == 6 && args[4] == "--environment"
            );
        if (args is ["run"] or ["run", "--port", _])
            return await Start();
        if (args is ["config", "validate"])
        {
            Console.WriteLine("Configuration valid. Restart the service after changes.");
            return 0;
        }
        if (args is ["config", "show"])
            return Display().Show();
        if (args is ["provider", ..])
            return await ProviderCommands.Provider(args, config, paths, modules);
        if (args is ["config", "show", "--effective"] or ["config", "get", _])
            return Display().Effective(args);
        if (args is ["address"])
        {
            Console.WriteLine(address);
            return 0;
        }
        return await Connections(args);
    }

    private ConfigurationDisplay Display() =>
        new(paths, modules, store, config, values, overridden);

    private async Task<int> Connections(string[] args)
    {
        IConfigurationSection[] connections = config
            .GetSection("Connections")
            .GetChildren()
            .ToArray();
        if (args is ["auth", "list"] or ["auth", "status"])
            return AuthenticationCommands.List(connections);
        if (
            args is ["auth", "login" or "logout", var id, ..]
            && (args.Length == 3 || args is [_, "login", _, "--stdin"] or [_, "logout", _, "--yes"])
        )
            return new AuthenticationCommands(paths, modules, store).Change(args, connections, id);
        return await ModelCommands.List(args, address, config, connections);
    }

    private async Task<int> Start()
    {
        Directory.SetCurrentDirectory(paths.Data);
        IReadOnlySet<string>? Grants(string key) =>
            config[key]
                ?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .ToHashSet(StringComparer.Ordinal);
        var principals = new LocalPrincipals(
            LocalPrincipals.Dedicated.Runner with
            {
                ResourceGrants = Grants("access.runner_grants"),
            },
            LocalPrincipals.Dedicated.Operator with
            {
                ResourceGrants = Grants("access.operator_grants"),
            }
        );
        var catalog = new Catalog();
        store.Protect(catalog.Secrets);
        await HostApplication.RunAsync(
            [],
            capabilities: catalog,
            principals: principals,
            modules: modules,
            settings: values
        );
        return 0;
    }
}

file sealed class ConfigurationDisplay(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    FileCredentials store,
    IConfiguration config,
    Dictionary<string, string?> values,
    HashSet<string> overridden
)
{
    private ProtectedValues Redaction()
    {
        var redaction = new ProtectedValues();
        store.Protect(redaction);
        foreach ((string? key, string? value) in values)
            if (
                LegacyEnvironment.IsSecretVariable(key)
                || key.EndsWith(":secret")
                || key.EndsWith("_TOKEN")
            )
                redaction.Register(value);
        return redaction;
    }

    internal int Show()
    {
        // Regenerate TOML from validated fields because comments may be sensitive.
        TomlTable document = Tomlyn.Toml.ToModel(
            Encoding.UTF8.GetString(Skills.ReadFile(paths.Config, 65536))
        );
        ProtectedValues redaction = Redaction();
        Show(document, "", redaction);
        return 0;
    }

    private static void Show(TomlTable table, string prefix, ProtectedValues redaction)
    {
        foreach ((string? key, object? value) in table)
        {
            if (value is Tomlyn.Model.TomlTable sub)
                Show(sub, prefix + key + ".", redaction);
            else
            {
                object safe = value switch
                {
                    string text => redaction.Redact(text),
                    Tomlyn.Model.TomlArray array => array
                        .Select(v => v is string item ? redaction.Redact(item) : v)
                        .ToArray(),
                    _ => value,
                };
                Console.WriteLine(
                    redaction.Redact(prefix + key) + " = " + JsonSerializer.Serialize(safe)
                );
            }
        }
    }

    private Dictionary<string, ModuleSetting> Schema()
    {
        Dictionary<string, ModuleSetting> schema = ServerConfiguration.Schema(modules);
        foreach (IConfigurationSection c in config.GetSection("Connections").GetChildren())
            foreach (string key in new[] { "type", "base_url", "credential" })
                if (c[key] != null)
                    schema[$"providers.{c.Key}.{key}"] = new(
                        $"Connections:{c.Key}:{key}",
                        "string",
                        "Configured connection"
                    );
        foreach (string key in new[] { "access.runner_grants", "access.operator_grants" })
            schema[key] = new(
                key,
                "string",
                "Principal resource grants",
                DefaultValue: "(unrestricted)"
            );
        return schema;
    }

    internal int Effective(string[] args)
    {
        Dictionary<string, ModuleSetting> schema = Schema();
        if (args[1] == "get" && !schema.ContainsKey(args[2]))
            throw new InvalidDataException("Unknown setting. See config reference.");
        ProtectedValues redact = Redaction();
        foreach (
            (string? name, ModuleSetting? rule) in schema.Where(
                k =>
                    args[1] == "show" || k.Key == args[2]
            )
        )
        {
            string? def = InstallationCommands.Default(name, rule);
            string? current = config[rule.Key];
            string display =
                rule.Type == "credential" && current != null
                    ? "[protected]"
                    : current ?? def ?? "(unset)";
            string source =
                current == null || current == def
                    ? "default or configured default"
                    : "configuration";
            if (overridden.Contains(rule.Key))
                source = "environment";
            Console.WriteLine(
                redact.Redact(
                    $"{name} = {JsonSerializer.Serialize(
                redact.Redact(
                display
            )
            )}  # {source}"
                )
            );
        }
        return 0;
    }
}

file sealed class AuthenticationCommands(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    FileCredentials store
)
{
    internal static int Set(string[] args, FileCredentials store)
    {
        string name = args[2];
        if (!WorkflowDesign.Identifier(name))
            throw new InvalidDataException("Invalid credential reference.");
        string? value = args.Length == 4 ? Console.ReadLine() : ReadSecret();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 || value.Any(char.IsControl))
            throw new InvalidDataException("Invalid credential.");
        store.Change(map => map["resource." + name] = value);
        Console.WriteLine("Credential stored. Restart the service to apply.");
        return 0;
    }

    internal static int List(IConfigurationSection[] connections)
    {
        if (connections.Length == 0)
            Console.WriteLine("No provider connections. Run orux provider add.");
        foreach (IConfigurationSection? c in connections)
        {
            string status =
                c["credential"] == null ? "no credential required" : CredentialStatus(c);
            Console.WriteLine($"{c.Key}\t{c["type"]}\t{status}");
        }
        return 0;
    }

    private static string CredentialStatus(IConfigurationSection c) =>
        c["secret"] == null ? "authentication required" : "credential stored";

    internal int Change(string[] args, IConfigurationSection[] connections, string id)
    {
        IConfigurationSection? c = connections.SingleOrDefault(c => c.Key == id);
        bool bootstrap =
            c == null
            && id == "openai"
            && args[1] == "login"
            && modules.Any(m => m is IProviderConfiguration);
        if (c == null && !bootstrap)
            throw new InvalidDataException("Unknown connection. Define it in config.toml first.");
        string reference = bootstrap
            ? "openai"
            : c!["credential"]
                ?? throw new InvalidDataException("This provider uses no credential.");
        string key = "provider." + reference;
        if (args[1] == "logout")
            Logout(args, id, reference, key);
        else
            Login(args, bootstrap, reference, key);
        Console.WriteLine("Credential store updated. Restart the service to apply.");
        return 0;
    }

    private void Logout(string[] args, string id, string reference, string key)
    {
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".config.lock"));
        IConfigurationRoot latest = new ConfigurationBuilder()
            .AddInMemoryCollection(ServerConfiguration.Load(paths, modules, store))
            .Build();
        if (latest[$"Connections:{id}:credential"] != reference)
            throw new InvalidDataException("Connection changed. Retry logout.");
        string[] affected = latest
            .GetSection("Connections")
            .GetChildren()
            .Where(x => x["credential"] == reference)
            .Select(x => x.Key)
            .ToArray();
        Console.WriteLine("Removing credential used by " + string.Join(", ", affected));
        if (
            affected.Length > 1
            && args.Length == 3
            && (Console.IsInputRedirected || Prompt("Remove shared credential? y/N", "n") != "y")
        )
            throw new InvalidDataException(
                "Credential retained. Use --yes to confirm shared removal."
            );
        store.Change(map => map.Remove(key));
    }

    private void Login(string[] args, bool bootstrap, string reference, string key)
    {
        string? secret = args.Length == 4 ? Console.ReadLine() : ReadSecret();
        if (string.IsNullOrWhiteSpace(secret) || secret.Length > 4096 || secret.Any(char.IsControl))
            throw new InvalidDataException("Invalid credential.");
        if (bootstrap)
            Bootstrap(reference);
        store.Change(map => map[key] = secret);
    }

    private void Bootstrap(string reference)
    {
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".config.lock"));
        Dictionary<string, string?> latest = ServerConfiguration.Load(paths, modules, store);
        if (
            !latest.Keys.Any(
                k =>
                    k.StartsWith("Connections:openai:", StringComparison.OrdinalIgnoreCase)
            )
        )
            PrivateFiles.Write(
                paths.Config,
                Encoding.UTF8.GetBytes(
                    File.ReadAllText(paths.Config)
                        + "\n[providers.openai]\ntype = \"openai\"\ncredential = \"openai\"\n"
                )
            );
        else if (latest["Connections:openai:credential"] != reference)
            throw new InvalidDataException("Connection changed. Retry login.");
    }

    private static string ReadSecret()
    {
        if (Console.IsInputRedirected)
            throw new InvalidDataException(
                "Use auth login CONNECTION --stdin for non-interactive input."
            );
        Console.Write("API key (hidden): ");
        var result = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(true);
            if (key.Key == ConsoleKey.Enter)
                break;
            if (key.Key == ConsoleKey.Backspace && result.Length > 0)
                result.Length--;
            else if (!char.IsControl(key.KeyChar) && result.Length < 4097)
                result.Append(key.KeyChar);
        }
        Console.WriteLine();
        return result.ToString();
    }
}

file static class ModelCommands
{
    internal static async Task<int> List(
        string[] args,
        string address,
        IConfiguration config,
        IConfigurationSection[] connections
    )
    {
        using var http = new HttpClient(
            new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }
        )
        {
            BaseAddress = new Uri(address),
            Timeout = TimeSpan.FromSeconds(10),
        };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            config["ORUX_OPERATOR_TOKEN"]
        );
        bool machine = args.LastOrDefault() == "--json";
        if (machine)
            args = args[..^1];
        if (
            args
            is ["models", "list" or "refresh"]
                or ["models", "list" or "refresh", "--provider", _]
        )
        {
            string[] names =
                args.Length == 4 ? [args[3]] : connections.Select(c => c.Key).ToArray();
            var results = new List<JsonElement>();
            foreach (string name in names)
            {
                JsonElement result = JsonSerializer.Deserialize<JsonElement>(
                    await http.GetStringAsync(
                        $"/v1/models/{Uri.EscapeDataString(
                    name
                )}?refresh={args[
                    1
                ] == "refresh"}"
                    )
                );
                results.Add(result);
                if (machine)
                    continue;
                Print(name, result);
            }
            if (machine)
                Console.WriteLine(JsonSerializer.Serialize(results));
            else if (names.Length == 0)
                Console.WriteLine("No provider connections. Run orux provider add.");
            return 0;
        }
        throw new InvalidDataException("Unknown command or options. Run orux --help.");
    }

    private static void Print(string name, JsonElement result)
    {
        Console.WriteLine(
            $"{name}: {DiscoveryStatus(
            result.GetProperty(
            "status"
        ).GetString()
        )}"
        );
        foreach (JsonElement model in result.GetProperty("models").EnumerateArray())
        {
            JsonElement caps = model.GetProperty("capabilities");
            Console.WriteLine(
                $"  {model.GetProperty(
                "id"
            ).GetString(),-28} tools: {caps.GetProperty(
                "toolCalling"
            )}   structured output: {caps.GetProperty(
                "structuredOutput"
            )}   reasoning: {caps.GetProperty(
                "reasoning"
            )}"
            );
        }
    }
}
