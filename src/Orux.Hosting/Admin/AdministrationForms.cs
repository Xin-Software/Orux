using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Workflows;
using Tomlyn;
using Tomlyn.Model;
using static Orux.Hosting.Administration;

namespace Orux.Hosting;

internal static partial class Administration
{
    internal static string Prompt(string label, string fallback)
    {
        if (Console.IsInputRedirected)
            throw new InvalidDataException($"Specify {label} for unattended use.");
        Console.Write($"{label} [{fallback}]: ");
        return Console.ReadLine()?.Trim() is { Length: > 0 } result ? result : fallback;
    }

    internal static void EditTable(
        InstallPaths paths,
        IReadOnlyList<IOruxModule> modules,
        Action<TomlTable> change,
        bool providerChange = false,
        Action<Action>? guard = null
    )
    {
        using FileStream held = PrivateFiles.Lock(Path.Combine(paths.ConfigDir, ".config.lock"));
        if (!PrivateFiles.Check(paths.Config))
            throw new InvalidDataException("Run orux setup first.");
        TomlTable table = Toml.ToModel(
            Encoding.UTF8.GetString(Skills.ReadFile(paths.Config, 65536))
        );
        change(table);
        string candidate = paths.Config + "." + Guid.NewGuid().ToString("N");
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Toml.FromModel(table));
            PrivateFiles.Write(candidate, bytes);
            Dictionary<string, string?> proposed = ServerConfiguration.Load(
                paths,
                modules,
                paths.Store,
                candidate
            );
            Validate(new ConfigurationBuilder().AddInMemoryCollection(proposed).Build(), modules);
            void Save() => PrivateFiles.Write(paths.Config, bytes);
            if (guard == null)
                Save();
            else
                guard(Save);
        }
        finally
        {
            File.Delete(candidate);
        }
        Console.WriteLine(
            providerChange
                ? "Provider configuration saved."
                : "Configuration saved. Run orux restart to apply."
        );
    }

    internal static TomlTable Section(TomlTable parent, string name)
    {
        if (!parent.TryGetValue(name, out object? child))
            parent[name] = child = new TomlTable();
        return child as TomlTable ?? throw new InvalidDataException($"Expected a table at {name}.");
    }

    internal static string DiscoveryStatus(string? status) =>
        status switch
        {
            "available" => "Provider reachable. Model discovery succeeded.",
            "authentication_required" =>
                "Credential missing. Run orux auth login with this connection name.",
            "authentication_rejected" =>
                "Access rejected. Check the API key and its model-list permission.",
            "unsupported" => "Model discovery unavailable for this integration. "
                + "Enter a model identifier in the workflow.",
            _ => "Provider unavailable. Check its endpoint and network connection.",
        };
}

internal sealed class ProviderCommands(
    IConfiguration config,
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules
)
{
    private readonly Dictionary<
        string,
        (ProviderSetup type, IProviderConfiguration module)
    > adapters = modules
        .OfType<IProviderConfiguration>()
        .SelectMany(module => module.DescribeProviders(config).Select(type => (type, module)))
        .ToDictionary(p => p.type.Type);
    private readonly IConfigurationSection[] connections = config
        .GetSection("Connections")
        .GetChildren()
        .ToArray();

    internal static Task<int> Provider(
        string[] args,
        IConfiguration config,
        InstallPaths paths,
        IReadOnlyList<IOruxModule> modules
    ) => new ProviderCommands(config, paths, modules).Run(args);

    private async Task<int> Run(string[] args)
    {
        bool json = args.LastOrDefault() == "--json";
        if (json)
            args = args[..^1];
        if (args is ["provider", "list"] or ["provider", "show", _])
            return List(args, json);
        if (args is ["provider", "test", var name])
            return await Test(name, json);
        if (args is ["provider", "remove", var remove, "--yes", .. var options])
        {
            bool confirmed = options.LastOrDefault() == "--allow-dynamic";
            if (confirmed)
                options = options[..^1];
            if (options is not ([] or ["--if-endpoint", _]))
                throw new InvalidDataException("Invalid provider removal options.");
            EditTable(
                paths,
                modules,
                t => Remove(Section(t, "providers"), remove, options.LastOrDefault()),
                providerChange: true,
                guard: save => ProviderRemoval.Remove(paths, remove, confirmed, save)
            );
            return 0;
        }
        return await Edit(args);
    }

    private void Remove(TomlTable providers, string name, string? expected)
    {
        if (!providers.TryGetValue(name, out object? value) || value is not TomlTable entry)
            throw new InvalidDataException("Unknown provider connection.");
        string endpoint = entry.TryGetValue("base_url", out object? url)
            ? (string)url : adapters[(string)entry["type"]].type.Endpoint.ToString();
        if (expected != null && endpoint != expected)
            throw new InvalidDataException("Connection changed. Retry removal.");
        providers.Remove(name);
    }

    private static string Credential(IConfigurationSection c)
    {
        if (c["credential"] == null)
            return "not required";
        return c["secret"] == null ? "missing" : "stored (unverified)";
    }

    private int List(string[] args, bool json)
    {
        var protectedValues = new ProtectedValues();
        paths.Store.Protect(protectedValues);
        var rows = connections
            .Where(c => args.Length == 2 || c.Key == args[2])
            .Select(
                c => new
                {
                    name = protectedValues.Redact(c.Key),
                    type = c["type"],
                    endpoint = protectedValues.Redact(
                        c["base_url"]
                            ?? adapters.GetValueOrDefault(c["type"]!).type?.Endpoint.ToString()
                            ?? "provider default"
                    ),
                    credential = Credential(c),
                }
            )
            .ToArray();
        if (args.Length == 3 && rows.Length == 0)
            throw new InvalidDataException("Unknown provider connection.");
        if (json)
            Console.WriteLine(protectedValues.Redact(JsonSerializer.Serialize(rows)));
        else if (rows.Length == 0)
            Console.WriteLine(
                "No provider connections. Run orux provider add, or use a deterministic workflow."
            );
        else
            foreach (var row in rows)
                Console.WriteLine(
                    protectedValues.Redact(
                        $"{row.name,-20} {row.type,-12} {row.endpoint}   "
                            + $"Credential: {row.credential}"
                    )
                );
        return 0;
    }

    private async Task<int> Test(string name, bool json)
    {
        IConfigurationSection c =
            connections.SingleOrDefault(c => c.Key == name)
            ?? throw new InvalidDataException("Unknown provider connection.");
        var protectedValues = new ProtectedValues();
        paths.Store.Protect(protectedValues);
        if (
            !adapters.TryGetValue(
                c["type"]!,
                out (ProviderSetup type, IProviderConfiguration module) registered
            )
        )
            throw new InvalidDataException("This provider has no connection test.");
        JsonElement result = JsonSerializer.SerializeToElement(
            await registered.module.TestConnection(config, name, protectedValues)
        );
        string? status = result.GetProperty("status").GetString();
        if (json)
            Console.WriteLine(result);
        else
            Console.WriteLine($"{name}: {DiscoveryStatus(status)}");
        return status == "available" ? 0 : 1;
    }

    private async Task<int> Edit(string[] args)
    {
        if (
            args.Length < 2
            || args[1] is not ("add" or "edit")
            || args.Length > 6
            || adapters.Count == 0
        )
            throw new InvalidDataException(
                "Use provider add|edit NAME TYPE [ENDPOINT [CREDENTIAL]], list, show NAME, "
                    + "test NAME or remove NAME --yes. Adding connections requires the AI profile."
            );
        string id = args.Length > 2 ? args[2] : Prompt("Connection name", "local");
        if (!WorkflowDesign.Identifier(id))
            throw new InvalidDataException("Invalid connection name.");
        IConfigurationSection? existing = connections.SingleOrDefault(c => c.Key == id);
        string type =
            args.Length > 3
                ? args[3]
                : Prompt(
                    "Provider type (" + string.Join(", ", adapters.Keys) + ")",
                    existing?["type"] ?? adapters.Keys.First()
                );
        if (
            !adapters.TryGetValue(
                type,
                out (ProviderSetup type, IProviderConfiguration module) adapter
            )
        )
            throw new InvalidDataException("Unknown provider type.");
        string endpoint = Endpoint(args, existing, type, adapter.type);
        Save(args, id, type, endpoint, existing, adapter.type);
        return await Verify(args, id, adapter.type);
    }

    private static string Endpoint(
        string[] args,
        IConfigurationSection? existing,
        string type,
        ProviderSetup adapter
    )
    {
        if (args.Length > 4)
            return args[4];
        string? configured = existing?["type"] == type ? existing["base_url"] : null;
        string endpoint = configured ?? adapter.Endpoint.ToString();
        if (args.Length <= 3 && !Console.IsInputRedirected)
            endpoint = Prompt("Service endpoint", endpoint);
        return endpoint;
    }

    private void Save(
        string[] args,
        string id,
        string type,
        string endpoint,
        IConfigurationSection? existing,
        ProviderSetup adapter
    )
    {
        string credential = args.Length > 5 ? args[5] : existing?["credential"] ?? id;
        if (!adapter.UsesApiKey && args.Length > 5)
            throw new InvalidDataException("This provider does not accept a credential.");
        EditTable(
            paths,
            modules,
            t =>
            {
                TomlTable providers = Section(t, "providers");
                if (providers.ContainsKey(id) != (args[1] == "edit"))
                    throw new InvalidDataException(
                        "Use add for a new connection or edit for an existing connection."
                    );
                TomlTable table = Section(providers, id);
                table["type"] = type;
                table["base_url"] = endpoint;
                if (adapter.UsesApiKey)
                    table["credential"] = credential;
                else
                    table.Remove("credential");
            },
            providerChange: true
        );
    }

    private async Task<int> Verify(string[] args, string id, ProviderSetup adapter)
    {
        if (adapter.UsesApiKey)
            Console.WriteLine($"Store the API key with orux auth login {id}.");
        Console.WriteLine($"Check the connection with orux provider test {id}.");
        if (args.Length <= 3 && !Console.IsInputRedirected)
        {
            if (
                adapter.UsesApiKey
                && Prompt("Store or replace the credential now? y/N", "n")
                    .Equals("y", StringComparison.OrdinalIgnoreCase)
            )
                if (await Execute(["auth", "login", id], modules) != 0)
                    return 1;
            if (
                Prompt("Verify by listing models? y/N", "n")
                    .Equals("y", StringComparison.OrdinalIgnoreCase)
            )
                return await Execute(["provider", "test", id], modules);
        }
        return 0;
    }
}

internal static class ServiceStatus
{
    private static string? Service(string key) =>
        Environment.GetEnvironmentVariable("ORUX_CLI_" + key) is { Length: > 0 } value
            ? value
            : null;

    private static bool Ready(HttpResponseMessage ready, out int pid)
    {
        pid = 0;
        if (
            !ready.IsSuccessStatusCode
            || !ready.Headers.TryGetValues("X-Orux-Pid", out IEnumerable<string>? ids)
        )
            return false;
        return int.TryParse(ids.SingleOrDefault(), out pid)
            && pid > 0
            && (Service("STATE") != "active" || Service("PID") == pid.ToString());
    }

    internal static async Task<int> Status(
        InstallPaths paths,
        IReadOnlyList<IOruxModule> modules,
        bool json
    )
    {
        var report = new Dictionary<string, object?>
        {
            ["Version"] = Service("VERSION"),
            ["Profile"] = Service("PROFILE"),
            ["Service"] = Service("STATE"),
            ["Automatic startup"] = Service("ENABLED"),
            ["Ready"] = false,
            ["Restart pending"] = null,
            ["Address"] = null,
            ["Uptime (s)"] = null,
            ["Memory (MiB)"] = null,
            ["Providers"] = null,
            ["Published workflows"] = null,
            ["Active executions"] = null,
            ["Pending interactions"] = null,
        };
        try
        {
            Dictionary<string, string?> values = ServerConfiguration.Load(
                paths,
                modules,
                paths.Store
            );
            ApplyEnvironment(values, modules);
            IConfigurationRoot cfg = new ConfigurationBuilder()
                .AddInMemoryCollection(values)
                .Build();
            string address = Validate(cfg, modules);
            report["Address"] = address;
            report["Providers"] = cfg.GetSection("Connections").GetChildren().Count();
            using var http = new HttpClient(
                new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }
            )
            {
                BaseAddress = new Uri(address),
                Timeout = TimeSpan.FromSeconds(2),
            };
            using HttpResponseMessage ready = await http.GetAsync("/health/ready");
            if (Ready(ready, out int pid))
            {
                report["Ready"] = true;
                // Process metrics belong to the managed unit.
                // A foreground listener has no unit PID.
                if (Service("PID") == pid.ToString())
                {
                    using System.Diagnostics.Process process =
                        System.Diagnostics.Process.GetProcessById(pid);
                    report["Restart pending"] = new[]
                    {
                        paths.Config,
                        Path.Combine(paths.ConfigDir, "auth.json"),
                    }.Any(
                        file =>
                            File.GetLastWriteTimeUtc(file) > process.StartTime.ToUniversalTime()
                    );
                    report["Uptime (s)"] = (long)(DateTime.Now - process.StartTime).TotalSeconds;
                    report["Memory (MiB)"] = Math.Round(process.WorkingSet64 / 1048576d, 1);
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            report["Diagnostic"] = "Run orux doctor for details.";
        }
        string ledger = Path.Combine(paths.Data, "orux.db");
        try
        {
            if (PrivateFiles.Check(paths.Data, true) && File.Exists(ledger))
            {
                Skills.CheckPath(ledger);
                using var db = new SqliteConnection(
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = ledger,
                        Mode = SqliteOpenMode.ReadOnly,
                        Pooling = false,
                    }.ToString()
                );
                db.Open();
                using SqliteCommand command = db.CreateCommand();
                command.CommandText = """
                    SELECT (SELECT count(*) FROM workflow_files),
                           (SELECT count(*) FROM runs WHERE state IN
                              ('queued','running','resuming','suspended','cancelling')),
                           (SELECT count(*) FROM block_questions WHERE state='pending')
                    """;
                using SqliteDataReader row = command.ExecuteReader();
                if (row.Read())
                {
                    report["Published workflows"] = row.GetInt64(0);
                    report["Active executions"] = row.GetInt64(1);
                    report["Pending interactions"] = row.GetInt64(2);
                }
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            report["Diagnostic"] = "Run orux doctor for details.";
        }
        if (json)
            Console.WriteLine(JsonSerializer.Serialize(report));
        else
            foreach ((string? label, object? value) in report)
                Console.WriteLine($"{label,-22}{value ?? "unavailable"}");
        return Equals(report["Ready"], true) ? 0 : 1;
    }
}

internal static class ServiceDiagnostics
{
    internal static async Task<int> Diagnose(InstallPaths paths, IReadOnlyList<IOruxModule> modules)
    {
        var report = new DiagnosticReport();
        IConfiguration? configuration = report.Configuration(paths, modules);
        report.Storage(paths);
        if (configuration != null)
            await Readiness(configuration, modules);
        report.Resources(paths);
        if (configuration != null)
            await report.Connections(configuration, paths, modules);
        return report.Failures == 0 ? 0 : 1;
    }

    private static async Task Readiness(
        IConfiguration configuration,
        IReadOnlyList<IOruxModule> modules
    )
    {
        using var http = new HttpClient(
            new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }
        )
        {
            Timeout = TimeSpan.FromSeconds(2),
        };
        try
        {
            using HttpResponseMessage ready = await http.GetAsync(
                Validate(configuration, modules) + "/health/ready"
            );
            Console.WriteLine(
                ready.IsSuccessStatusCode && ready.Headers.Contains("X-Orux-Pid")
                    ? "PASS  Service readiness"
                    : "WARN  Service is not ready. Inspect orux logs."
            );
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            Console.WriteLine("WARN  No response from the service. Use orux start or orux run.");
        }
    }

    internal static void CheckDatabase(string file)
    {
        Skills.CheckPath(file);
        using var db = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = file,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString()
        );
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "PRAGMA quick_check";
        if (!Equals(command.ExecuteScalar(), "ok"))
            throw new InvalidDataException(
                "SQLite integrity check failed. Restore a verified backup."
            );
        if (Path.GetFileName(file) == "orux.db")
            Orux.Persistence.Sqlite.RunStore.CheckSchema(db, Protocol.Owner);
        if (Path.GetFileName(file) == "elsa.db")
        {
            command.CommandText = "SELECT 1 FROM sqlite_schema WHERE name='__EFMigrationsHistory'";
            if (command.ExecuteScalar() != null)
                throw new InvalidDataException(
                    "Legacy Elsa schema. Keep the previous installation and "
                        + "follow the database migration guide."
                );
        }
    }
}

file sealed class DiagnosticReport
{
    internal int Failures { get; private set; }

    private void Check(string name, Action check)
    {
        try
        {
            check();
            Console.WriteLine($"PASS  {name}");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Failures++;
            Console.WriteLine(
                $"FAIL  {name}: "
                    + (
                        e is InvalidDataException or IOException
                            ? e.Message
                            : "Check access, permissions and file integrity."
                    )
            );
        }
    }

    internal IConfiguration? Configuration(InstallPaths paths, IReadOnlyList<IOruxModule> modules)
    {
        IConfiguration? configuration = null;
        Check(
            "Configuration",
            () =>
            {
                if (!PrivateFiles.Check(paths.ConfigDir, true))
                    throw new InvalidDataException("Run orux setup.");
                Dictionary<string, string?> values = ServerConfiguration.Load(
                    paths,
                    modules,
                    paths.Store
                );
                ApplyEnvironment(values, modules);
                IConfigurationRoot proposed = new ConfigurationBuilder()
                    .AddInMemoryCollection(values)
                    .Build();
                Validate(proposed, modules);
                configuration = proposed;
            }
        );
        return configuration;
    }

    internal void Storage(InstallPaths paths)
    {
        Check(
            "Credential store",
            () =>
            {
                if (
                    !PrivateFiles.Check(paths.ConfigDir, true)
                    || paths.Store.Find("server.token") == null
                )
                    throw new InvalidDataException("Run orux setup.");
            }
        );
        Check(
            "Storage permissions",
            () =>
            {
                if (!PrivateFiles.Check(paths.Data, true))
                    throw new InvalidDataException("Data directory missing. Run orux setup.");
            }
        );
        foreach (string name in new[] { "orux.db", "elsa.db" })
        {
            string file = Path.Combine(paths.Data, name);
            if (!File.Exists(file))
            {
                Console.WriteLine($"N/A   {name} has not been created.");
                continue;
            }
            Check(name, () => ServiceDiagnostics.CheckDatabase(file));
        }
    }

    internal void Resources(InstallPaths paths)
    {
        Check(
            "Memory",
            () =>
                Console.WriteLine(
                    File.ReadLines("/proc/meminfo").First(line => line.StartsWith("MemAvailable:"))
                )
        );
        Check(
            "Disk space",
            () =>
            {
                DriveInfo mount =
                    DriveInfo
                        .GetDrives()
                        .Where(
                            d =>
                                paths.Data.StartsWith(d.Name.TrimEnd('/') + "/") ||
                                paths.Data == d.Name
                        )
                        .MaxBy(d => d.Name.Length)
                    ?? new DriveInfo("/");
                Console.WriteLine(
                    $"{mount.AvailableFreeSpace / 1048576} MiB available on {mount.Name}"
                );
            }
        );
        Console.WriteLine(
            File.Exists("/usr/bin/bwrap")
                ? "PASS  Bubblewrap installed"
                : "WARN  Install Bubblewrap for MXC on Linux."
        );
    }

    internal async Task Connections(
        IConfiguration configuration,
        InstallPaths paths,
        IReadOnlyList<IOruxModule> modules
    )
    {
        foreach (IConfigurationSection c in configuration.GetSection("Connections").GetChildren())
        {
            try
            {
                int verified = await ProviderCommands.Provider(
                    ["provider", "test", c.Key],
                    configuration,
                    paths,
                    modules
                );
                Console.WriteLine($"{(verified == 0 ? "PASS" : "FAIL")}  Connection {c.Key}");
                if (verified != 0)
                    Failures++;
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                Failures++;
                Console.WriteLine($"FAIL  Connection {c.Key}: check its endpoint and credential.");
            }
        }
    }
}
